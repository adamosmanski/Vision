#include "Module.h"
#include "Frames/FrameSource.h"
#include "Frames/PixelFormats.h"
#include "Frames/ProcessName.h"
#include "Frames/SharedFrame.h"

#include <dshow.h>
#include <ks.h>

#include <algorithm>
#include <atomic>
#include <mutex>
#include <new>
#include <thread>

namespace
{
    constexpr wchar_t PinName[] = L"Capture";
    constexpr REFERENCE_TIME Second = 10'000'000;

    uint32_t ImageSize(const vc::VideoFormat& format)
    {
        return ((format.width * 3 + 3) & ~3u) * format.height;
    }

    void FreeMediaType(AM_MEDIA_TYPE& type)
    {
        if (type.cbFormat && type.pbFormat) CoTaskMemFree(type.pbFormat);
        type.cbFormat = 0;
        type.pbFormat = nullptr;
        if (type.pUnk)
        {
            type.pUnk->Release();
            type.pUnk = nullptr;
        }
    }

    void DeleteMediaType(AM_MEDIA_TYPE* type)
    {
        if (!type) return;
        FreeMediaType(*type);
        CoTaskMemFree(type);
    }

    HRESULT CopyMediaType(AM_MEDIA_TYPE& target, const AM_MEDIA_TYPE& source)
    {
        target = source;
        if (source.cbFormat)
        {
            target.pbFormat = static_cast<BYTE*>(CoTaskMemAlloc(source.cbFormat));
            if (!target.pbFormat)
            {
                target.cbFormat = 0;
                return E_OUTOFMEMORY;
            }
            std::memcpy(target.pbFormat, source.pbFormat, source.cbFormat);
        }
        if (target.pUnk) target.pUnk->AddRef();
        return S_OK;
    }

    HRESULT FillMediaType(AM_MEDIA_TYPE& type, const vc::VideoFormat& format)
    {
        auto* info = static_cast<VIDEOINFOHEADER*>(CoTaskMemAlloc(sizeof(VIDEOINFOHEADER)));
        if (!info) return E_OUTOFMEMORY;
        ZeroMemory(info, sizeof(VIDEOINFOHEADER));

        uint32_t size = ImageSize(format);
        info->AvgTimePerFrame = Second / format.fps;
        info->dwBitRate = size * 8 * format.fps;
        info->bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
        info->bmiHeader.biWidth = static_cast<LONG>(format.width);
        info->bmiHeader.biHeight = static_cast<LONG>(format.height);
        info->bmiHeader.biPlanes = 1;
        info->bmiHeader.biBitCount = 24;
        info->bmiHeader.biCompression = BI_RGB;
        info->bmiHeader.biSizeImage = size;

        ZeroMemory(&type, sizeof(type));
        type.majortype = MEDIATYPE_Video;
        type.subtype = MEDIASUBTYPE_RGB24;
        type.bFixedSizeSamples = TRUE;
        type.bTemporalCompression = FALSE;
        type.lSampleSize = size;
        type.formattype = FORMAT_VideoInfo;
        type.cbFormat = sizeof(VIDEOINFOHEADER);
        type.pbFormat = reinterpret_cast<BYTE*>(info);
        return S_OK;
    }

    AM_MEDIA_TYPE* CreateMediaType(const vc::VideoFormat& format)
    {
        auto* type = static_cast<AM_MEDIA_TYPE*>(CoTaskMemAlloc(sizeof(AM_MEDIA_TYPE)));
        if (!type) return nullptr;
        if (FAILED(FillMediaType(*type, format)))
        {
            CoTaskMemFree(type);
            return nullptr;
        }
        return type;
    }

    int MatchFormat(const AM_MEDIA_TYPE* type)
    {
        if (!type || type->majortype != MEDIATYPE_Video || type->subtype != MEDIASUBTYPE_RGB24) return -1;
        if (type->formattype != FORMAT_VideoInfo || type->cbFormat < sizeof(VIDEOINFOHEADER) || !type->pbFormat) return -1;

        auto* info = reinterpret_cast<const VIDEOINFOHEADER*>(type->pbFormat);
        if (info->bmiHeader.biBitCount != 24 || info->bmiHeader.biCompression != BI_RGB) return -1;

        uint32_t fps = info->AvgTimePerFrame > 0 ? static_cast<uint32_t>((Second + info->AvgTimePerFrame / 2) / info->AvgTimePerFrame) : 0;
        int sameSize = -1;
        for (uint32_t i = 0; i < vc::FormatCount; i++)
        {
            const auto& format = vc::Formats[i];
            if (info->bmiHeader.biWidth != static_cast<LONG>(format.width) || info->bmiHeader.biHeight != static_cast<LONG>(format.height))
                continue;
            if (fps == format.fps) return static_cast<int>(i);
            if (sameSize < 0) sameSize = static_cast<int>(i);
        }
        return fps == 0 ? sameSize : -1;
    }

    class Filter;

    class MediaTypeEnum final : public IEnumMediaTypes
    {
    public:
        MediaTypeEnum(uint32_t first, uint32_t position = 0) : _first(first), _position(position) { vc::AddObject(); }
        ~MediaTypeEnum() { vc::ReleaseObject(); }

        STDMETHODIMP QueryInterface(REFIID riid, void** result) override
        {
            if (!result) return E_POINTER;
            if (riid == IID_IUnknown || riid == IID_IEnumMediaTypes)
            {
                *result = static_cast<IEnumMediaTypes*>(this);
                AddRef();
                return S_OK;
            }
            *result = nullptr;
            return E_NOINTERFACE;
        }

        STDMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&_refs); }

        STDMETHODIMP_(ULONG) Release() override
        {
            ULONG refs = InterlockedDecrement(&_refs);
            if (refs == 0) delete this;
            return refs;
        }

        STDMETHODIMP Next(ULONG count, AM_MEDIA_TYPE** types, ULONG* fetched) override
        {
            if (!types) return E_POINTER;
            if (count > 1 && !fetched) return E_INVALIDARG;
            ULONG done = 0;
            while (done < count && _position < vc::FormatCount)
            {
                uint32_t index = (_first + _position) % vc::FormatCount;
                types[done] = CreateMediaType(vc::Formats[index]);
                if (!types[done]) break;
                done++;
                _position++;
            }
            if (fetched) *fetched = done;
            return done == count ? S_OK : S_FALSE;
        }

        STDMETHODIMP Skip(ULONG count) override
        {
            _position = std::min<uint32_t>(_position + count, vc::FormatCount);
            return _position < vc::FormatCount ? S_OK : S_FALSE;
        }

        STDMETHODIMP Reset() override
        {
            _position = 0;
            return S_OK;
        }

        STDMETHODIMP Clone(IEnumMediaTypes** result) override
        {
            if (!result) return E_POINTER;
            *result = new (std::nothrow) MediaTypeEnum(_first, _position);
            return *result ? S_OK : E_OUTOFMEMORY;
        }

    private:
        volatile ULONG _refs = 1;
        uint32_t _first;
        uint32_t _position;
    };

    class PinEnum final : public IEnumPins
    {
    public:
        PinEnum(IPin* pin, ULONG position = 0) : _pin(pin), _position(position)
        {
            _pin->AddRef();
            vc::AddObject();
        }

        ~PinEnum()
        {
            _pin->Release();
            vc::ReleaseObject();
        }

        STDMETHODIMP QueryInterface(REFIID riid, void** result) override
        {
            if (!result) return E_POINTER;
            if (riid == IID_IUnknown || riid == IID_IEnumPins)
            {
                *result = static_cast<IEnumPins*>(this);
                AddRef();
                return S_OK;
            }
            *result = nullptr;
            return E_NOINTERFACE;
        }

        STDMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&_refs); }

        STDMETHODIMP_(ULONG) Release() override
        {
            ULONG refs = InterlockedDecrement(&_refs);
            if (refs == 0) delete this;
            return refs;
        }

        STDMETHODIMP Next(ULONG count, IPin** pins, ULONG* fetched) override
        {
            if (!pins) return E_POINTER;
            if (count > 1 && !fetched) return E_INVALIDARG;
            ULONG done = 0;
            if (count > 0 && _position == 0)
            {
                pins[0] = _pin;
                _pin->AddRef();
                _position = 1;
                done = 1;
            }
            if (fetched) *fetched = done;
            return done == count ? S_OK : S_FALSE;
        }

        STDMETHODIMP Skip(ULONG count) override
        {
            ULONG skipped = std::min<ULONG>(count, 1 - _position);
            _position += skipped;
            return skipped == count ? S_OK : S_FALSE;
        }

        STDMETHODIMP Reset() override
        {
            _position = 0;
            return S_OK;
        }

        STDMETHODIMP Clone(IEnumPins** result) override
        {
            if (!result) return E_POINTER;
            *result = new (std::nothrow) PinEnum(_pin, _position);
            return *result ? S_OK : E_OUTOFMEMORY;
        }

    private:
        volatile ULONG _refs = 1;
        IPin* _pin;
        ULONG _position;
    };

    class OutputPin final : public IPin, public IAMStreamConfig, public IKsPropertySet
    {
    public:
        OutputPin(Filter& filter, std::recursive_mutex& lock) : _filter(filter), _lock(lock), _frames(_shared) {}

        ~OutputPin()
        {
            Inactive();
            ReleaseConnection();
        }

        STDMETHODIMP QueryInterface(REFIID riid, void** result) override
        {
            if (!result) return E_POINTER;
            if (riid == IID_IUnknown || riid == IID_IPin) *result = static_cast<IPin*>(this);
            else if (riid == IID_IAMStreamConfig) *result = static_cast<IAMStreamConfig*>(this);
            else if (riid == IID_IKsPropertySet) *result = static_cast<IKsPropertySet*>(this);
            else
            {
                *result = nullptr;
                return E_NOINTERFACE;
            }
            AddRef();
            return S_OK;
        }

        STDMETHODIMP_(ULONG) AddRef() override;
        STDMETHODIMP_(ULONG) Release() override;

        STDMETHODIMP Connect(IPin* receiver, const AM_MEDIA_TYPE* type) override;

        STDMETHODIMP ReceiveConnection(IPin*, const AM_MEDIA_TYPE*) override { return E_UNEXPECTED; }

        STDMETHODIMP Disconnect() override;

        STDMETHODIMP ConnectedTo(IPin** pin) override
        {
            if (!pin) return E_POINTER;
            std::lock_guard lock(_lock);
            *pin = _peer;
            if (!_peer) return VFW_E_NOT_CONNECTED;
            _peer->AddRef();
            return S_OK;
        }

        STDMETHODIMP ConnectionMediaType(AM_MEDIA_TYPE* type) override
        {
            if (!type) return E_POINTER;
            std::lock_guard lock(_lock);
            if (!_peer)
            {
                ZeroMemory(type, sizeof(*type));
                return VFW_E_NOT_CONNECTED;
            }
            return CopyMediaType(*type, _type);
        }

        STDMETHODIMP QueryPinInfo(PIN_INFO* info) override;

        STDMETHODIMP QueryDirection(PIN_DIRECTION* direction) override
        {
            if (!direction) return E_POINTER;
            *direction = PINDIR_OUTPUT;
            return S_OK;
        }

        STDMETHODIMP QueryId(LPWSTR* id) override
        {
            if (!id) return E_POINTER;
            size_t bytes = sizeof(PinName);
            *id = static_cast<LPWSTR>(CoTaskMemAlloc(bytes));
            if (!*id) return E_OUTOFMEMORY;
            std::memcpy(*id, PinName, bytes);
            return S_OK;
        }

        STDMETHODIMP QueryAccept(const AM_MEDIA_TYPE* type) override { return MatchFormat(type) >= 0 ? S_OK : S_FALSE; }

        STDMETHODIMP EnumMediaTypes(IEnumMediaTypes** result) override
        {
            if (!result) return E_POINTER;
            *result = new (std::nothrow) MediaTypeEnum(static_cast<uint32_t>(_format));
            return *result ? S_OK : E_OUTOFMEMORY;
        }

        STDMETHODIMP QueryInternalConnections(IPin**, ULONG*) override { return E_NOTIMPL; }
        STDMETHODIMP EndOfStream() override { return E_UNEXPECTED; }
        STDMETHODIMP BeginFlush() override { return E_UNEXPECTED; }
        STDMETHODIMP EndFlush() override { return E_UNEXPECTED; }
        STDMETHODIMP NewSegment(REFERENCE_TIME, REFERENCE_TIME, double) override { return S_OK; }

        STDMETHODIMP SetFormat(AM_MEDIA_TYPE* type) override;

        STDMETHODIMP GetFormat(AM_MEDIA_TYPE** type) override
        {
            if (!type) return E_POINTER;
            std::lock_guard lock(_lock);
            if (_peer)
            {
                *type = static_cast<AM_MEDIA_TYPE*>(CoTaskMemAlloc(sizeof(AM_MEDIA_TYPE)));
                if (!*type) return E_OUTOFMEMORY;
                HRESULT hr = CopyMediaType(**type, _type);
                if (FAILED(hr))
                {
                    CoTaskMemFree(*type);
                    *type = nullptr;
                }
                return hr;
            }
            *type = CreateMediaType(vc::Formats[_format]);
            return *type ? S_OK : E_OUTOFMEMORY;
        }

        STDMETHODIMP GetNumberOfCapabilities(int* count, int* size) override
        {
            if (!count || !size) return E_POINTER;
            *count = static_cast<int>(vc::FormatCount);
            *size = sizeof(VIDEO_STREAM_CONFIG_CAPS);
            return S_OK;
        }

        STDMETHODIMP GetStreamCaps(int index, AM_MEDIA_TYPE** type, BYTE* caps) override
        {
            if (!type || !caps) return E_POINTER;
            if (index < 0 || static_cast<uint32_t>(index) >= vc::FormatCount) return S_FALSE;
            const auto& format = vc::Formats[index];
            *type = CreateMediaType(format);
            if (!*type) return E_OUTOFMEMORY;

            auto* config = reinterpret_cast<VIDEO_STREAM_CONFIG_CAPS*>(caps);
            ZeroMemory(config, sizeof(*config));
            SIZE size = { static_cast<LONG>(format.width), static_cast<LONG>(format.height) };
            REFERENCE_TIME interval = Second / format.fps;
            LONG bits = static_cast<LONG>(ImageSize(format) * 8 * format.fps);
            config->guid = FORMAT_VideoInfo;
            config->VideoStandard = 0;
            config->InputSize = size;
            config->MinCroppingSize = size;
            config->MaxCroppingSize = size;
            config->CropGranularityX = 1;
            config->CropGranularityY = 1;
            config->CropAlignX = 1;
            config->CropAlignY = 1;
            config->MinOutputSize = size;
            config->MaxOutputSize = size;
            config->OutputGranularityX = 1;
            config->OutputGranularityY = 1;
            config->MinFrameInterval = interval;
            config->MaxFrameInterval = interval;
            config->MinBitsPerSecond = bits;
            config->MaxBitsPerSecond = bits;
            return S_OK;
        }

        STDMETHODIMP Set(REFGUID, DWORD, LPVOID, DWORD, LPVOID, DWORD) override { return E_NOTIMPL; }

        STDMETHODIMP Get(REFGUID set, DWORD id, LPVOID, DWORD, LPVOID data, DWORD size, DWORD* returned) override
        {
            if (set != AMPROPSETID_Pin) return E_PROP_SET_UNSUPPORTED;
            if (id != AMPROPERTY_PIN_CATEGORY) return E_PROP_ID_UNSUPPORTED;
            if (!data && !returned) return E_POINTER;
            if (returned) *returned = sizeof(GUID);
            if (!data) return S_OK;
            if (size < sizeof(GUID)) return E_UNEXPECTED;
            *static_cast<GUID*>(data) = PIN_CATEGORY_CAPTURE;
            return S_OK;
        }

        STDMETHODIMP QuerySupported(REFGUID set, DWORD id, DWORD* support) override
        {
            if (set != AMPROPSETID_Pin) return E_PROP_SET_UNSUPPORTED;
            if (id != AMPROPERTY_PIN_CATEGORY) return E_PROP_ID_UNSUPPORTED;
            if (support) *support = KSPROPERTY_SUPPORT_GET;
            return S_OK;
        }

        HRESULT Active()
        {
            std::lock_guard lock(_lock);
            if (!_peer || !_allocator || _thread.joinable()) return S_OK;
            HRESULT hr = _allocator->Commit();
            if (FAILED(hr)) return hr;
            _stop = false;
            _thread = std::thread([this] { Stream(); });
            return S_OK;
        }

        void Inactive()
        {
            std::thread thread;
            {
                std::lock_guard lock(_lock);
                _stop = true;
                if (_allocator) _allocator->Decommit();
                thread = std::move(_thread);
            }
            if (thread.joinable()) thread.join();
        }

    private:
        HRESULT TryConnect(IPin* receiver, const AM_MEDIA_TYPE& type, int format);
        HRESULT DecideAllocator(IMemInputPin* input, uint32_t size, IMemAllocator** result);
        void ReleaseConnection();
        void Stream();

        Filter& _filter;
        std::recursive_mutex& _lock;
        IPin* _peer = nullptr;
        IMemInputPin* _input = nullptr;
        IMemAllocator* _allocator = nullptr;
        AM_MEDIA_TYPE _type = {};
        int _format = 0;
        int _connected = 0;
        std::thread _thread;
        std::atomic<bool> _stop = false;
        vc::SharedFrame _shared;
        vc::FrameSource _frames;
    };

    class ControlChannel
    {
    public:
        LONG Get(uint32_t id)
        {
            std::lock_guard lock(_lock);
            Ensure();
            return _shared.Control(id);
        }

        HRESULT Set(uint32_t id, LONG value)
        {
            std::lock_guard lock(_lock);
            if (!Ensure()) return VFW_E_NOT_CONNECTED;
            return _shared.RequestControl(id, value) ? S_OK : E_FAIL;
        }

    private:
        bool Ensure()
        {
            if (_shared.IsOpen()) return true;
            uint64_t now = GetTickCount64();
            if (_lastOpen != 0 && now - _lastOpen < 500) return false;
            _lastOpen = now;
            return _shared.Open(vc::LocalMapping);
        }

        std::mutex _lock;
        vc::SharedFrame _shared;
        uint64_t _lastOpen = 0;
    };

    HRESULT ControlRange(int id, long* minimum, long* maximum, long* step, long* standard, long* caps, long manual)
    {
        if (id < 0) return E_PROP_ID_UNSUPPORTED;
        if (!minimum || !maximum || !step || !standard || !caps) return E_POINTER;
        const auto& range = vc::ControlRanges[id];
        *minimum = range.minimum;
        *maximum = range.maximum;
        *step = range.step;
        *standard = range.standard;
        *caps = manual;
        return S_OK;
    }

    class ProcAmp final : public IAMVideoProcAmp
    {
    public:
        ProcAmp(IUnknown& owner, ControlChannel& channel) : _owner(owner), _channel(channel) {}

        STDMETHODIMP QueryInterface(REFIID riid, void** result) override
        {
            if (!result) return E_POINTER;
            if (riid == IID_IAMVideoProcAmp)
            {
                *result = static_cast<IAMVideoProcAmp*>(this);
                AddRef();
                return S_OK;
            }
            return _owner.QueryInterface(riid, result);
        }

        STDMETHODIMP_(ULONG) AddRef() override { return _owner.AddRef(); }
        STDMETHODIMP_(ULONG) Release() override { return _owner.Release(); }

        STDMETHODIMP GetRange(long property, long* minimum, long* maximum, long* step, long* standard, long* caps) override
        {
            return ControlRange(Map(property), minimum, maximum, step, standard, caps, VideoProcAmp_Flags_Manual);
        }

        STDMETHODIMP Set(long property, long value, long) override
        {
            int id = Map(property);
            return id < 0 ? E_PROP_ID_UNSUPPORTED : _channel.Set(static_cast<uint32_t>(id), value);
        }

        STDMETHODIMP Get(long property, long* value, long* flags) override
        {
            int id = Map(property);
            if (id < 0) return E_PROP_ID_UNSUPPORTED;
            if (!value || !flags) return E_POINTER;
            *value = _channel.Get(static_cast<uint32_t>(id));
            *flags = VideoProcAmp_Flags_Manual;
            return S_OK;
        }

    private:
        static int Map(long property)
        {
            switch (property)
            {
            case VideoProcAmp_Brightness: return vc::ControlBrightness;
            case VideoProcAmp_Contrast: return vc::ControlContrast;
            case VideoProcAmp_WhiteBalance: return vc::ControlWhiteBalance;
            default: return -1;
            }
        }

        IUnknown& _owner;
        ControlChannel& _channel;
    };

    class CameraControl final : public IAMCameraControl
    {
    public:
        CameraControl(IUnknown& owner, ControlChannel& channel) : _owner(owner), _channel(channel) {}

        STDMETHODIMP QueryInterface(REFIID riid, void** result) override
        {
            if (!result) return E_POINTER;
            if (riid == IID_IAMCameraControl)
            {
                *result = static_cast<IAMCameraControl*>(this);
                AddRef();
                return S_OK;
            }
            return _owner.QueryInterface(riid, result);
        }

        STDMETHODIMP_(ULONG) AddRef() override { return _owner.AddRef(); }
        STDMETHODIMP_(ULONG) Release() override { return _owner.Release(); }

        STDMETHODIMP GetRange(long property, long* minimum, long* maximum, long* step, long* standard, long* caps) override
        {
            return ControlRange(Map(property), minimum, maximum, step, standard, caps, CameraControl_Flags_Manual);
        }

        STDMETHODIMP Set(long property, long value, long) override
        {
            int id = Map(property);
            return id < 0 ? E_PROP_ID_UNSUPPORTED : _channel.Set(static_cast<uint32_t>(id), value);
        }

        STDMETHODIMP Get(long property, long* value, long* flags) override
        {
            int id = Map(property);
            if (id < 0) return E_PROP_ID_UNSUPPORTED;
            if (!value || !flags) return E_POINTER;
            *value = _channel.Get(static_cast<uint32_t>(id));
            *flags = CameraControl_Flags_Manual;
            return S_OK;
        }

    private:
        static int Map(long property)
        {
            switch (property)
            {
            case CameraControl_Zoom: return vc::ControlZoom;
            case CameraControl_Pan: return vc::ControlPan;
            case CameraControl_Tilt: return vc::ControlTilt;
            default: return -1;
            }
        }

        IUnknown& _owner;
        ControlChannel& _channel;
    };

    class Filter final : public IBaseFilter, public IAMFilterMiscFlags
    {
    public:
        Filter()
            : _pin(*this, _lock),
              _procAmp(*static_cast<IBaseFilter*>(this), _controls),
              _cameraControl(*static_cast<IBaseFilter*>(this), _controls)
        {
            vc::AddObject();
        }

        ~Filter()
        {
            _pin.Inactive();
            if (_clock) _clock->Release();
            vc::ReleaseObject();
        }

        STDMETHODIMP QueryInterface(REFIID riid, void** result) override
        {
            if (!result) return E_POINTER;
            if (riid == IID_IUnknown || riid == IID_IBaseFilter || riid == IID_IMediaFilter || riid == IID_IPersist)
                *result = static_cast<IBaseFilter*>(this);
            else if (riid == IID_IAMFilterMiscFlags)
                *result = static_cast<IAMFilterMiscFlags*>(this);
            else if (riid == IID_IAMVideoProcAmp)
                *result = static_cast<IAMVideoProcAmp*>(&_procAmp);
            else if (riid == IID_IAMCameraControl)
                *result = static_cast<IAMCameraControl*>(&_cameraControl);
            else if (riid == IID_IAMStreamConfig || riid == IID_IKsPropertySet)
                return _pin.QueryInterface(riid, result);
            else
            {
                *result = nullptr;
                return E_NOINTERFACE;
            }
            AddRef();
            return S_OK;
        }

        STDMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&_refs); }

        STDMETHODIMP_(ULONG) Release() override
        {
            ULONG refs = InterlockedDecrement(&_refs);
            if (refs == 0) delete this;
            return refs;
        }

        STDMETHODIMP GetClassID(CLSID* clsid) override
        {
            if (!clsid) return E_POINTER;
            *clsid = vc::CLSID_Filter;
            return S_OK;
        }

        STDMETHODIMP Stop() override
        {
            _pin.Inactive();
            std::lock_guard lock(_lock);
            _state = State_Stopped;
            return S_OK;
        }

        STDMETHODIMP Pause() override
        {
            std::lock_guard lock(_lock);
            if (_state == State_Stopped)
            {
                HRESULT hr = _pin.Active();
                if (FAILED(hr)) return hr;
            }
            _state = State_Paused;
            return S_OK;
        }

        STDMETHODIMP Run(REFERENCE_TIME start) override
        {
            std::lock_guard lock(_lock);
            if (_state == State_Stopped)
            {
                HRESULT hr = _pin.Active();
                if (FAILED(hr)) return hr;
            }
            _start = start;
            _state = State_Running;
            return S_OK;
        }

        STDMETHODIMP GetState(DWORD, FILTER_STATE* state) override
        {
            if (!state) return E_POINTER;
            std::lock_guard lock(_lock);
            *state = _state;
            return _state == State_Paused ? VFW_S_CANT_CUE : S_OK;
        }

        STDMETHODIMP SetSyncSource(IReferenceClock* clock) override
        {
            std::lock_guard lock(_lock);
            if (clock) clock->AddRef();
            if (_clock) _clock->Release();
            _clock = clock;
            return S_OK;
        }

        STDMETHODIMP GetSyncSource(IReferenceClock** clock) override
        {
            if (!clock) return E_POINTER;
            std::lock_guard lock(_lock);
            *clock = _clock;
            if (_clock) _clock->AddRef();
            return S_OK;
        }

        STDMETHODIMP EnumPins(IEnumPins** result) override
        {
            if (!result) return E_POINTER;
            *result = new (std::nothrow) PinEnum(&_pin);
            return *result ? S_OK : E_OUTOFMEMORY;
        }

        STDMETHODIMP FindPin(LPCWSTR id, IPin** pin) override
        {
            if (!id || !pin) return E_POINTER;
            if (wcscmp(id, PinName) != 0)
            {
                *pin = nullptr;
                return VFW_E_NOT_FOUND;
            }
            *pin = &_pin;
            _pin.AddRef();
            return S_OK;
        }

        STDMETHODIMP QueryFilterInfo(FILTER_INFO* info) override
        {
            if (!info) return E_POINTER;
            std::lock_guard lock(_lock);
            wcsncpy_s(info->achName, _name, _TRUNCATE);
            info->pGraph = _graph;
            if (_graph) _graph->AddRef();
            return S_OK;
        }

        STDMETHODIMP JoinFilterGraph(IFilterGraph* graph, LPCWSTR name) override
        {
            std::lock_guard lock(_lock);
            _graph = graph;
            wcsncpy_s(_name, name ? name : L"", _TRUNCATE);
            return S_OK;
        }

        STDMETHODIMP QueryVendorInfo(LPWSTR*) override { return E_NOTIMPL; }

        STDMETHODIMP_(ULONG) GetMiscFlags() override { return AM_FILTER_MISC_FLAGS_IS_SOURCE; }

        FILTER_STATE State()
        {
            std::lock_guard lock(_lock);
            return _state;
        }

        bool StreamTime(REFERENCE_TIME& time)
        {
            std::lock_guard lock(_lock);
            if (!_clock) return false;
            REFERENCE_TIME now = 0;
            if (FAILED(_clock->GetTime(&now))) return false;
            time = now - _start;
            return true;
        }

        IFilterGraph* Graph()
        {
            std::lock_guard lock(_lock);
            return _graph;
        }

    private:
        friend class OutputPin;

        volatile ULONG _refs = 1;
        std::recursive_mutex _lock;
        OutputPin _pin;
        ControlChannel _controls;
        ProcAmp _procAmp;
        CameraControl _cameraControl;
        FILTER_STATE _state = State_Stopped;
        IReferenceClock* _clock = nullptr;
        IFilterGraph* _graph = nullptr;
        REFERENCE_TIME _start = 0;
        wchar_t _name[MAX_FILTER_NAME] = {};
    };

    ULONG OutputPin::AddRef() { return _filter.AddRef(); }

    ULONG OutputPin::Release() { return _filter.Release(); }

    HRESULT OutputPin::QueryPinInfo(PIN_INFO* info)
    {
        if (!info) return E_POINTER;
        info->pFilter = &_filter;
        _filter.AddRef();
        info->dir = PINDIR_OUTPUT;
        wcsncpy_s(info->achName, PinName, _TRUNCATE);
        return S_OK;
    }

    HRESULT OutputPin::Connect(IPin* receiver, const AM_MEDIA_TYPE* type)
    {
        if (!receiver) return E_POINTER;
        std::lock_guard lock(_lock);
        if (_peer) return VFW_E_ALREADY_CONNECTED;
        if (_filter.State() != State_Stopped) return VFW_E_NOT_STOPPED;

        bool partial = !type || type->majortype == GUID_NULL || type->subtype == GUID_NULL || type->formattype == GUID_NULL;
        if (!partial)
        {
            int format = MatchFormat(type);
            if (format < 0) return VFW_E_TYPE_NOT_ACCEPTED;
            return TryConnect(receiver, *type, format);
        }

        for (uint32_t i = 0; i < vc::FormatCount; i++)
        {
            int format = static_cast<int>((static_cast<uint32_t>(_format) + i) % vc::FormatCount);
            AM_MEDIA_TYPE candidate = {};
            if (FAILED(FillMediaType(candidate, vc::Formats[format]))) return E_OUTOFMEMORY;
            HRESULT hr = TryConnect(receiver, candidate, format);
            FreeMediaType(candidate);
            if (SUCCEEDED(hr)) return hr;
        }
        return VFW_E_NO_ACCEPTABLE_TYPES;
    }

    HRESULT OutputPin::TryConnect(IPin* receiver, const AM_MEDIA_TYPE& type, int format)
    {
        HRESULT hr = receiver->ReceiveConnection(this, &type);
        if (FAILED(hr)) return hr;

        IMemInputPin* input = nullptr;
        hr = receiver->QueryInterface(IID_PPV_ARGS(&input));
        IMemAllocator* allocator = nullptr;
        if (SUCCEEDED(hr)) hr = DecideAllocator(input, ImageSize(vc::Formats[format]), &allocator);
        if (FAILED(hr))
        {
            if (input) input->Release();
            receiver->Disconnect();
            return hr;
        }

        hr = CopyMediaType(_type, type);
        if (FAILED(hr))
        {
            allocator->Release();
            input->Release();
            receiver->Disconnect();
            return hr;
        }

        _peer = receiver;
        _peer->AddRef();
        _input = input;
        _allocator = allocator;
        _format = format;
        _connected = format;
        return S_OK;
    }

    HRESULT OutputPin::DecideAllocator(IMemInputPin* input, uint32_t size, IMemAllocator** result)
    {
        ALLOCATOR_PROPERTIES wanted = {};
        input->GetAllocatorRequirements(&wanted);

        IMemAllocator* allocator = nullptr;
        HRESULT hr = input->GetAllocator(&allocator);
        if (FAILED(hr))
            hr = CoCreateInstance(CLSID_MemoryAllocator, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&allocator));
        if (FAILED(hr)) return hr;

        ALLOCATOR_PROPERTIES properties = {};
        properties.cBuffers = std::max<long>(wanted.cBuffers, 3);
        properties.cbBuffer = static_cast<long>(size);
        properties.cbAlign = std::max<long>(wanted.cbAlign, 1);
        properties.cbPrefix = wanted.cbPrefix;

        ALLOCATOR_PROPERTIES actual = {};
        hr = allocator->SetProperties(&properties, &actual);
        if (SUCCEEDED(hr) && actual.cbBuffer < static_cast<long>(size)) hr = E_FAIL;
        if (SUCCEEDED(hr)) hr = input->NotifyAllocator(allocator, FALSE);
        if (FAILED(hr))
        {
            allocator->Release();
            return hr;
        }
        *result = allocator;
        return S_OK;
    }

    void OutputPin::ReleaseConnection()
    {
        if (_allocator) _allocator->Release();
        if (_input) _input->Release();
        if (_peer) _peer->Release();
        _allocator = nullptr;
        _input = nullptr;
        _peer = nullptr;
        FreeMediaType(_type);
        ZeroMemory(&_type, sizeof(_type));
    }

    HRESULT OutputPin::Disconnect()
    {
        std::lock_guard lock(_lock);
        if (!_peer) return S_FALSE;
        if (_filter.State() != State_Stopped) return VFW_E_NOT_STOPPED;
        ReleaseConnection();
        return S_OK;
    }

    HRESULT OutputPin::SetFormat(AM_MEDIA_TYPE* type)
    {
        if (!type) return E_POINTER;
        int format = MatchFormat(type);
        if (format < 0) return VFW_E_INVALIDMEDIATYPE;

        std::lock_guard lock(_lock);
        if (_filter.State() != State_Stopped) return VFW_E_NOT_STOPPED;
        _format = format;
        if (!_peer || format == _connected) return S_OK;

        if (_peer->QueryAccept(type) != S_OK) return VFW_E_INVALIDMEDIATYPE;
        IFilterGraph* graph = _filter.Graph();
        return graph ? graph->Reconnect(this) : S_OK;
    }

    void OutputPin::Stream()
    {
        IMemAllocator* allocator = nullptr;
        IMemInputPin* input = nullptr;
        vc::VideoFormat format;
        {
            std::lock_guard lock(_lock);
            allocator = _allocator;
            input = _input;
            if (allocator) allocator->AddRef();
            if (input) input->AddRef();
            format = vc::Formats[_connected];
        }
        if (!allocator || !input)
        {
            if (allocator) allocator->Release();
            if (input) input->Release();
            return;
        }

        const REFERENCE_TIME interval = Second / format.fps;
        const uint32_t size = ImageSize(format);
        LARGE_INTEGER frequency, origin;
        QueryPerformanceFrequency(&frequency);
        QueryPerformanceCounter(&origin);
        uint64_t frame = 0;
        uint64_t lastOpen = 0;
        uint64_t lastName = 0;
        const std::wstring client = vc::CurrentProcessName();

        while (!_stop)
        {
            LARGE_INTEGER now;
            QueryPerformanceCounter(&now);
            REFERENCE_TIME elapsed = static_cast<REFERENCE_TIME>((now.QuadPart - origin.QuadPart) * Second / frequency.QuadPart);
            REFERENCE_TIME due = static_cast<REFERENCE_TIME>(frame) * interval;
            if (elapsed < due)
            {
                Sleep(static_cast<DWORD>(std::max<REFERENCE_TIME>((due - elapsed) / 10'000, 1)));
                continue;
            }
            if (elapsed - due > interval * 4)
                frame = static_cast<uint64_t>(elapsed / interval);

            if (_filter.State() != State_Running)
            {
                Sleep(10);
                QueryPerformanceCounter(&origin);
                frame = 0;
                continue;
            }

            if (!_shared.IsOpen() && GetTickCount64() - lastOpen > 500)
            {
                lastOpen = GetTickCount64();
                _shared.Open(vc::LocalMapping);
            }
            if (_shared.IsOpen() && GetTickCount64() - lastName > 2000)
            {
                lastName = GetTickCount64();
                _shared.SetReaderName(client.c_str());
            }

            IMediaSample* sample = nullptr;
            if (FAILED(allocator->GetBuffer(&sample, nullptr, nullptr, 0)) || !sample) break;

            BYTE* data = nullptr;
            if (SUCCEEDED(sample->GetPointer(&data)) && sample->GetSize() >= static_cast<long>(size))
            {
                vc::ToRgb24BottomUp(_frames.Next(format.width, format.height), format.width, format.height, data);
                sample->SetActualDataLength(static_cast<long>(size));

                REFERENCE_TIME start = static_cast<REFERENCE_TIME>(frame) * interval;
                REFERENCE_TIME streamTime = 0;
                if (_filter.StreamTime(streamTime)) start = streamTime;
                REFERENCE_TIME end = start + interval;
                sample->SetTime(&start, &end);
                sample->SetSyncPoint(TRUE);
            }

            HRESULT hr = input->Receive(sample);
            sample->Release();
            if (hr != S_OK) break;
            frame++;
        }

        allocator->Release();
        input->Release();
    }
}

namespace vc
{
    HRESULT CreateFilter(REFIID riid, void** result)
    {
        auto* filter = new (std::nothrow) Filter();
        if (!filter) return E_OUTOFMEMORY;
        HRESULT hr = filter->QueryInterface(riid, result);
        filter->Release();
        return hr;
    }
}
