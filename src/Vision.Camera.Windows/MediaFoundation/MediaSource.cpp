#include "Module.h"
#include "Frames/FrameSource.h"
#include "Frames/PixelFormats.h"
#include "Frames/SharedFrame.h"

#include <mfapi.h>
#include <mferror.h>
#include <mfidl.h>
#include <mfvirtualcamera.h>
#include <ks.h>
#include <ksproxy.h>
#include <ksmedia.h>
#include <sddl.h>
#include <wrl.h>

#include <algorithm>
#include <mutex>
#include <vector>

using Microsoft::WRL::ChainInterfaces;
using Microsoft::WRL::ClassicCom;
using Microsoft::WRL::ComPtr;
using Microsoft::WRL::Make;
using Microsoft::WRL::RuntimeClass;
using Microsoft::WRL::RuntimeClassFlags;

namespace
{
    constexpr DWORD StreamId = 0;
    constexpr LONGLONG Second = 10'000'000;

    HRESULT NotFound() { return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND); }

    HRESULT CreateVideoType(const GUID& subtype, const vc::VideoFormat& format, IMFMediaType** result)
    {
        ComPtr<IMFMediaType> type;
        HRESULT hr = MFCreateMediaType(&type);
        if (FAILED(hr)) return hr;

        bool nv12 = subtype == MFVideoFormat_NV12;
        UINT32 stride = nv12 ? format.width : format.width * 4;
        UINT32 size = nv12 ? format.width * format.height * 3 / 2 : format.width * format.height * 4;

        type->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video);
        type->SetGUID(MF_MT_SUBTYPE, subtype);
        MFSetAttributeSize(type.Get(), MF_MT_FRAME_SIZE, format.width, format.height);
        MFSetAttributeRatio(type.Get(), MF_MT_FRAME_RATE, format.fps, 1);
        MFSetAttributeRatio(type.Get(), MF_MT_PIXEL_ASPECT_RATIO, 1, 1);
        type->SetUINT32(MF_MT_INTERLACE_MODE, MFVideoInterlace_Progressive);
        type->SetUINT32(MF_MT_ALL_SAMPLES_INDEPENDENT, TRUE);
        type->SetUINT32(MF_MT_FIXED_SIZE_SAMPLES, TRUE);
        type->SetUINT32(MF_MT_DEFAULT_STRIDE, stride);
        type->SetUINT32(MF_MT_SAMPLE_SIZE, size);
        type->SetUINT32(MF_MT_AVG_BITRATE, size * 8 * format.fps);

        *result = type.Detach();
        return S_OK;
    }

    HRESULT Describe(void* data, ULONG length, ULONG* returned, ULONG membersFlags, ULONG memberSize, ULONG memberFlags,
        const void* member)
    {
        const ULONG full = sizeof(KSPROPERTY_DESCRIPTION) + sizeof(KSPROPERTY_MEMBERSHEADER) + memberSize;
        const ULONG access = KSPROPERTY_TYPE_BASICSUPPORT | KSPROPERTY_TYPE_GET | KSPROPERTY_TYPE_SET | KSPROPERTY_TYPE_DEFAULTVALUES;
        if (length == 0 || !data)
        {
            *returned = full;
            return HRESULT_FROM_WIN32(ERROR_MORE_DATA);
        }
        if (length == sizeof(ULONG))
        {
            *static_cast<ULONG*>(data) = access;
            *returned = sizeof(ULONG);
            return S_OK;
        }
        if (length < sizeof(KSPROPERTY_DESCRIPTION)) return HRESULT_FROM_WIN32(ERROR_INSUFFICIENT_BUFFER);

        auto* description = static_cast<KSPROPERTY_DESCRIPTION*>(data);
        description->AccessFlags = access;
        description->DescriptionSize = full;
        description->PropTypeSet.Set = KSPROPTYPESETID_General;
        description->PropTypeSet.Id = VT_I4;
        description->PropTypeSet.Flags = 0;
        description->MembersListCount = 1;
        description->Reserved = 0;
        if (length < full)
        {
            *returned = sizeof(KSPROPERTY_DESCRIPTION);
            return S_OK;
        }

        auto* header = reinterpret_cast<KSPROPERTY_MEMBERSHEADER*>(description + 1);
        header->MembersFlags = membersFlags;
        header->MembersSize = memberSize;
        header->MembersCount = 1;
        header->Flags = memberFlags;
        std::memcpy(header + 1, member, memberSize);
        *returned = full;
        return S_OK;
    }

    HRESULT HandleControl(vc::SharedFrame& shared, uint32_t id, ULONG flags, void* data, ULONG length, ULONG* returned)
    {
        ULONG ignored = 0;
        if (!returned) returned = &ignored;
        *returned = 0;
        const auto& range = vc::ControlRanges[id];

        if (flags & KSPROPERTY_TYPE_BASICSUPPORT)
        {
            KSPROPERTY_STEPPING_LONG stepping = {};
            stepping.SteppingDelta = static_cast<ULONG>(range.step);
            stepping.Bounds.SignedMinimum = range.minimum;
            stepping.Bounds.SignedMaximum = range.maximum;
            return Describe(data, length, returned, KSPROPERTY_MEMBER_STEPPEDRANGES, sizeof(stepping), 0, &stepping);
        }

        if (flags & KSPROPERTY_TYPE_DEFAULTVALUES)
        {
            LONG standard = range.standard;
            return Describe(data, length, returned, KSPROPERTY_MEMBER_VALUES, sizeof(standard), KSPROPERTY_MEMBER_FLAG_DEFAULT, &standard);
        }

        if (flags & (KSPROPERTY_TYPE_GET | KSPROPERTY_TYPE_SET))
        {
            if (length == 0 || !data)
            {
                *returned = sizeof(KSPROPERTY_VIDEOPROCAMP_S);
                return HRESULT_FROM_WIN32(ERROR_MORE_DATA);
            }
            if (length < sizeof(KSPROPERTY_VIDEOPROCAMP_S)) return HRESULT_FROM_WIN32(ERROR_INSUFFICIENT_BUFFER);

            auto* value = static_cast<KSPROPERTY_VIDEOPROCAMP_S*>(data);
            if (flags & KSPROPERTY_TYPE_SET)
                return shared.RequestControl(id, value->Value) ? S_OK : HRESULT_FROM_WIN32(ERROR_NOT_READY);

            value->Value = shared.Control(id);
            value->Flags = KSPROPERTY_VIDEOPROCAMP_FLAGS_MANUAL;
            value->Capabilities = KSPROPERTY_VIDEOPROCAMP_FLAGS_MANUAL;
            *returned = sizeof(KSPROPERTY_VIDEOPROCAMP_S);
            return S_OK;
        }

        return E_INVALIDARG;
    }

    int ControlFor(const KSPROPERTY& property)
    {
        if (IsEqualGUID(property.Set, PROPSETID_VIDCAP_VIDEOPROCAMP))
        {
            switch (property.Id)
            {
            case KSPROPERTY_VIDEOPROCAMP_BRIGHTNESS: return vc::ControlBrightness;
            case KSPROPERTY_VIDEOPROCAMP_CONTRAST: return vc::ControlContrast;
            case KSPROPERTY_VIDEOPROCAMP_WHITEBALANCE: return vc::ControlWhiteBalance;
            default: return -1;
            }
        }
        if (IsEqualGUID(property.Set, PROPSETID_VIDCAP_CAMERACONTROL))
        {
            switch (property.Id)
            {
            case KSPROPERTY_CAMERACONTROL_ZOOM: return vc::ControlZoom;
            case KSPROPERTY_CAMERACONTROL_PAN: return vc::ControlPan;
            case KSPROPERTY_CAMERACONTROL_TILT: return vc::ControlTilt;
            default: return -1;
            }
        }
        return -1;
    }

    bool OpenFrames(vc::SharedFrame& shared)
    {
        PSECURITY_DESCRIPTOR descriptor = nullptr;
        if (ConvertStringSecurityDescriptorToSecurityDescriptorW(
                L"D:(A;;GA;;;SY)(A;;GA;;;LS)(A;;GA;;;BA)(A;;GA;;;IU)(A;;GA;;;AU)", SDDL_REVISION_1, &descriptor, nullptr))
        {
            SECURITY_ATTRIBUTES security = { sizeof(security), descriptor, FALSE };
            bool created = shared.Create(vc::GlobalMapping, &security);
            LocalFree(descriptor);
            if (created) return true;
        }
        return shared.Open(vc::LocalMapping);
    }

    class MediaStream final : public RuntimeClass<RuntimeClassFlags<ClassicCom>,
        ChainInterfaces<IMFMediaStream2, IMFMediaStream, IMFMediaEventGenerator>, IKsControl>
    {
    public:
        MediaStream() : _frames(_shared)
        {
            _timer = CreateWaitableTimerExW(nullptr, nullptr, CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, TIMER_ALL_ACCESS);
            if (!_timer) _timer = CreateWaitableTimerExW(nullptr, nullptr, 0, TIMER_ALL_ACCESS);
            vc::AddObject();
        }

        ~MediaStream() override
        {
            if (_timer) CloseHandle(_timer);
            vc::ReleaseObject();
        }

        HRESULT Initialize(IMFMediaSource* source)
        {
            _source = source;
            HRESULT hr = MFCreateEventQueue(&_queue);
            if (FAILED(hr)) return hr;

            std::vector<ComPtr<IMFMediaType>> types;
            for (const GUID& subtype : { MFVideoFormat_NV12, MFVideoFormat_RGB32 })
            {
                for (const auto& format : vc::Formats)
                {
                    ComPtr<IMFMediaType> type;
                    hr = CreateVideoType(subtype, format, &type);
                    if (FAILED(hr)) return hr;
                    types.push_back(type);
                }
            }

            std::vector<IMFMediaType*> raw;
            for (auto& type : types) raw.push_back(type.Get());
            hr = MFCreateStreamDescriptor(StreamId, static_cast<DWORD>(raw.size()), raw.data(), &_descriptor);
            if (FAILED(hr)) return hr;

            ComPtr<IMFMediaTypeHandler> handler;
            hr = _descriptor->GetMediaTypeHandler(&handler);
            if (SUCCEEDED(hr)) hr = handler->SetCurrentMediaType(raw[0]);
            if (SUCCEEDED(hr)) hr = _descriptor->SetGUID(MF_DEVICESTREAM_STREAM_CATEGORY, PINNAME_VIDEO_CAPTURE);
            if (SUCCEEDED(hr)) hr = _descriptor->SetUINT32(MF_DEVICESTREAM_STREAM_ID, StreamId);
            if (SUCCEEDED(hr)) hr = _descriptor->SetUINT32(MF_DEVICESTREAM_FRAMESERVER_SHARED, 1);
            if (SUCCEEDED(hr)) hr = _descriptor->SetUINT32(MF_DEVICESTREAM_ATTRIBUTE_FRAMESOURCE_TYPES, MFFrameSourceTypes_Color);
            if (FAILED(hr)) return hr;

            OpenFrames(_shared);
            return S_OK;
        }

        IMFStreamDescriptor* Descriptor() const { return _descriptor.Get(); }

        HRESULT Control(uint32_t id, ULONG flags, void* data, ULONG length, ULONG* returned)
        {
            std::lock_guard lock(_lock);
            if (!_shared.IsOpen()) OpenFrames(_shared);
            return HandleControl(_shared, id, flags, data, length, returned);
        }

        void SetAllocator(IMFVideoSampleAllocatorEx* allocator)
        {
            std::lock_guard lock(_lock);
            _allocator = allocator;
        }

        HRESULT Start(IMFMediaType* type)
        {
            std::lock_guard lock(_lock);
            if (!_queue) return MF_E_SHUTDOWN;

            GUID subtype = GUID_NULL;
            UINT32 width = 0, height = 0, fps = 0, denominator = 1;
            HRESULT hr = type->GetGUID(MF_MT_SUBTYPE, &subtype);
            if (SUCCEEDED(hr)) hr = MFGetAttributeSize(type, MF_MT_FRAME_SIZE, &width, &height);
            if (SUCCEEDED(hr)) hr = MFGetAttributeRatio(type, MF_MT_FRAME_RATE, &fps, &denominator);
            if (FAILED(hr)) return hr;
            if (width == 0 || height == 0 || width > vc::MaxWidth || height > vc::MaxHeight) return MF_E_INVALIDMEDIATYPE;
            if (subtype != MFVideoFormat_NV12 && subtype != MFVideoFormat_RGB32) return MF_E_INVALIDMEDIATYPE;

            _subtype = subtype;
            _width = width;
            _height = height;
            _duration = fps > 0 ? Second * (denominator ? denominator : 1) / fps : Second / 30;

            if (_allocator)
            {
                hr = _allocator->InitializeSampleAllocator(10, type);
                if (FAILED(hr)) _allocator.Reset();
            }

            if (!_shared.IsOpen()) OpenFrames(_shared);

            _nextTime = 0;
            _state = MF_STREAM_STATE_RUNNING;
            return _queue->QueueEventParamVar(MEStreamStarted, GUID_NULL, S_OK, nullptr);
        }

        HRESULT Stop()
        {
            std::lock_guard lock(_lock);
            if (!_queue) return MF_E_SHUTDOWN;
            _state = MF_STREAM_STATE_STOPPED;
            if (_allocator) _allocator->UninitializeSampleAllocator();
            return _queue->QueueEventParamVar(MEStreamStopped, GUID_NULL, S_OK, nullptr);
        }

        void Shutdown()
        {
            std::lock_guard lock(_lock);
            if (_queue) _queue->Shutdown();
            _queue.Reset();
            if (_allocator) _allocator->UninitializeSampleAllocator();
            _allocator.Reset();
            _source.Reset();
            _shared.Close();
            _state = MF_STREAM_STATE_STOPPED;
        }

        STDMETHODIMP BeginGetEvent(IMFAsyncCallback* callback, IUnknown* state) override
        {
            std::lock_guard lock(_lock);
            return _queue ? _queue->BeginGetEvent(callback, state) : MF_E_SHUTDOWN;
        }

        STDMETHODIMP EndGetEvent(IMFAsyncResult* result, IMFMediaEvent** event) override
        {
            std::lock_guard lock(_lock);
            return _queue ? _queue->EndGetEvent(result, event) : MF_E_SHUTDOWN;
        }

        STDMETHODIMP GetEvent(DWORD flags, IMFMediaEvent** event) override
        {
            ComPtr<IMFMediaEventQueue> queue;
            {
                std::lock_guard lock(_lock);
                queue = _queue;
            }
            return queue ? queue->GetEvent(flags, event) : MF_E_SHUTDOWN;
        }

        STDMETHODIMP QueueEvent(MediaEventType type, REFGUID extended, HRESULT status, const PROPVARIANT* data) override
        {
            std::lock_guard lock(_lock);
            return _queue ? _queue->QueueEventParamVar(type, extended, status, data) : MF_E_SHUTDOWN;
        }

        STDMETHODIMP GetMediaSource(IMFMediaSource** source) override
        {
            if (!source) return E_POINTER;
            std::lock_guard lock(_lock);
            if (!_source) return MF_E_SHUTDOWN;
            return _source.CopyTo(source);
        }

        STDMETHODIMP GetStreamDescriptor(IMFStreamDescriptor** descriptor) override
        {
            if (!descriptor) return E_POINTER;
            std::lock_guard lock(_lock);
            if (!_descriptor) return MF_E_SHUTDOWN;
            return _descriptor.CopyTo(descriptor);
        }

        STDMETHODIMP RequestSample(IUnknown* token) override
        {
            WaitForNextFrame();

            std::lock_guard lock(_lock);
            if (!_queue) return MF_E_SHUTDOWN;
            if (_state != MF_STREAM_STATE_RUNNING) return MF_E_INVALIDREQUEST;

            ComPtr<IMFSample> sample;
            HRESULT hr = CreateSample(&sample);
            if (FAILED(hr)) return hr;

            ComPtr<IMFMediaBuffer> buffer;
            hr = sample->GetBufferByIndex(0, &buffer);
            if (FAILED(hr)) return hr;
            hr = Fill(buffer.Get());
            if (FAILED(hr)) return hr;

            LONGLONG now = MFGetSystemTime();
            _nextTime = _nextTime == 0 || now - _nextTime > _duration * 2 ? now + _duration : _nextTime + _duration;
            sample->SetSampleTime(now);
            sample->SetSampleDuration(_duration);
            if (token) sample->SetUnknown(MFSampleExtension_Token, token);
            return _queue->QueueEventParamUnk(MEMediaSample, GUID_NULL, S_OK, sample.Get());
        }

        STDMETHODIMP SetStreamState(MF_STREAM_STATE state) override
        {
            std::lock_guard lock(_lock);
            if (!_queue) return MF_E_SHUTDOWN;
            if (state == _state) return S_OK;
            if (state == MF_STREAM_STATE_PAUSED) return MF_E_INVALID_STATE_TRANSITION;
            _state = state;
            return S_OK;
        }

        STDMETHODIMP GetStreamState(MF_STREAM_STATE* state) override
        {
            if (!state) return E_POINTER;
            std::lock_guard lock(_lock);
            *state = _state;
            return S_OK;
        }

        STDMETHODIMP KsProperty(PKSPROPERTY property, ULONG propertyLength, LPVOID data, ULONG dataLength, ULONG* returned) override
        {
            if (returned) *returned = 0;
            if (!property || propertyLength < sizeof(KSPROPERTY)) return E_INVALIDARG;
            int id = ControlFor(*property);
            if (id < 0) return NotFound();
            return Control(static_cast<uint32_t>(id), property->Flags, data, dataLength, returned);
        }

        STDMETHODIMP KsMethod(PKSMETHOD, ULONG, LPVOID, ULONG, ULONG* returned) override
        {
            if (returned) *returned = 0;
            return NotFound();
        }

        STDMETHODIMP KsEvent(PKSEVENT, ULONG, LPVOID, ULONG, ULONG* returned) override
        {
            if (returned) *returned = 0;
            return NotFound();
        }

    private:
        void WaitForNextFrame()
        {
            LONGLONG wait = 0;
            {
                std::lock_guard lock(_lock);
                if (_state != MF_STREAM_STATE_RUNNING || _nextTime == 0) return;
                wait = std::min(_nextTime - MFGetSystemTime(), _duration);
            }
            if (wait <= 0) return;

            if (_timer)
            {
                LARGE_INTEGER due;
                due.QuadPart = -wait;
                if (SetWaitableTimer(_timer, &due, 0, nullptr, nullptr, FALSE))
                {
                    WaitForSingleObject(_timer, static_cast<DWORD>(wait / 10'000 + 50));
                    return;
                }
            }
            Sleep(static_cast<DWORD>(wait / 10'000));
        }

        HRESULT CreateSample(IMFSample** result)
        {
            if (_allocator && SUCCEEDED(_allocator->AllocateSample(result))) return S_OK;

            ComPtr<IMFSample> sample;
            ComPtr<IMFMediaBuffer> buffer;
            HRESULT hr = MFCreateSample(&sample);
            if (SUCCEEDED(hr)) hr = MFCreate2DMediaBuffer(_width, _height, _subtype.Data1, FALSE, &buffer);
            if (SUCCEEDED(hr)) hr = sample->AddBuffer(buffer.Get());
            if (SUCCEEDED(hr)) *result = sample.Detach();
            return hr;
        }

        HRESULT Fill(IMFMediaBuffer* buffer)
        {
            const uint8_t* bgr = _frames.Next(_width, _height);

            ComPtr<IMF2DBuffer2> buffer2d;
            if (SUCCEEDED(buffer->QueryInterface(IID_PPV_ARGS(&buffer2d))))
            {
                BYTE* scanline = nullptr;
                BYTE* start = nullptr;
                LONG pitch = 0;
                DWORD length = 0;
                HRESULT hr = buffer2d->Lock2DSize(MF2DBuffer_LockFlags_Write, &scanline, &pitch, &start, &length);
                if (FAILED(hr)) return hr;
                if (_subtype == MFVideoFormat_NV12)
                    vc::ToNv12(bgr, _width, _height, scanline, static_cast<uint32_t>(pitch));
                else
                    vc::ToRgb32(bgr, _width, _height, scanline, pitch);
                return buffer2d->Unlock2D();
            }

            BYTE* data = nullptr;
            DWORD capacity = 0;
            HRESULT hr = buffer->Lock(&data, &capacity, nullptr);
            if (FAILED(hr)) return hr;
            DWORD needed = _subtype == MFVideoFormat_NV12 ? _width * _height * 3 / 2 : _width * _height * 4;
            if (capacity >= needed)
            {
                if (_subtype == MFVideoFormat_NV12)
                    vc::ToNv12(bgr, _width, _height, data, _width);
                else
                    vc::ToRgb32(bgr, _width, _height, data, static_cast<int32_t>(_width * 4));
                buffer->SetCurrentLength(needed);
            }
            buffer->Unlock();
            return capacity >= needed ? S_OK : MF_E_BUFFERTOOSMALL;
        }

        std::recursive_mutex _lock;
        ComPtr<IMFMediaSource> _source;
        ComPtr<IMFMediaEventQueue> _queue;
        ComPtr<IMFStreamDescriptor> _descriptor;
        ComPtr<IMFVideoSampleAllocatorEx> _allocator;
        vc::SharedFrame _shared;
        vc::FrameSource _frames;
        MF_STREAM_STATE _state = MF_STREAM_STATE_STOPPED;
        GUID _subtype = MFVideoFormat_NV12;
        UINT32 _width = vc::Formats[0].width;
        UINT32 _height = vc::Formats[0].height;
        LONGLONG _duration = Second / 30;
        LONGLONG _nextTime = 0;
        HANDLE _timer = nullptr;
    };

    class MediaSource final : public RuntimeClass<RuntimeClassFlags<ClassicCom>,
        ChainInterfaces<IMFMediaSourceEx, IMFMediaSource, IMFMediaEventGenerator>,
        IMFGetService, IKsControl, IMFSampleAllocatorControl>
    {
    public:
        MediaSource() { vc::AddObject(); }
        ~MediaSource() override { vc::ReleaseObject(); }

        HRESULT Initialize(IMFAttributes* attributes)
        {
            HRESULT hr = MFCreateAttributes(&_attributes, 4);
            if (SUCCEEDED(hr) && attributes) hr = attributes->CopyAllItems(_attributes.Get());
            if (FAILED(hr)) return hr;

            AddSensorProfiles();

            hr = MFCreateEventQueue(&_queue);
            if (FAILED(hr)) return hr;

            _stream = Make<MediaStream>();
            if (!_stream) return E_OUTOFMEMORY;
            hr = _stream->Initialize(this);
            if (FAILED(hr)) return hr;

            IMFStreamDescriptor* descriptors[] = { _stream->Descriptor() };
            hr = MFCreatePresentationDescriptor(1, descriptors, &_presentation);
            if (SUCCEEDED(hr)) hr = _presentation->SelectStream(0);
            return hr;
        }

        STDMETHODIMP BeginGetEvent(IMFAsyncCallback* callback, IUnknown* state) override
        {
            std::lock_guard lock(_lock);
            return _queue ? _queue->BeginGetEvent(callback, state) : MF_E_SHUTDOWN;
        }

        STDMETHODIMP EndGetEvent(IMFAsyncResult* result, IMFMediaEvent** event) override
        {
            std::lock_guard lock(_lock);
            return _queue ? _queue->EndGetEvent(result, event) : MF_E_SHUTDOWN;
        }

        STDMETHODIMP GetEvent(DWORD flags, IMFMediaEvent** event) override
        {
            ComPtr<IMFMediaEventQueue> queue;
            {
                std::lock_guard lock(_lock);
                queue = _queue;
            }
            return queue ? queue->GetEvent(flags, event) : MF_E_SHUTDOWN;
        }

        STDMETHODIMP QueueEvent(MediaEventType type, REFGUID extended, HRESULT status, const PROPVARIANT* data) override
        {
            std::lock_guard lock(_lock);
            return _queue ? _queue->QueueEventParamVar(type, extended, status, data) : MF_E_SHUTDOWN;
        }

        STDMETHODIMP GetCharacteristics(DWORD* characteristics) override
        {
            if (!characteristics) return E_POINTER;
            std::lock_guard lock(_lock);
            if (!_queue) return MF_E_SHUTDOWN;
            *characteristics = MFMEDIASOURCE_IS_LIVE;
            return S_OK;
        }

        STDMETHODIMP CreatePresentationDescriptor(IMFPresentationDescriptor** descriptor) override
        {
            if (!descriptor) return E_POINTER;
            std::lock_guard lock(_lock);
            if (!_queue) return MF_E_SHUTDOWN;
            return _presentation->Clone(descriptor);
        }

        STDMETHODIMP Start(IMFPresentationDescriptor* descriptor, const GUID* timeFormat, const PROPVARIANT*) override
        {
            if (!descriptor) return E_INVALIDARG;
            if (timeFormat && *timeFormat != GUID_NULL) return MF_E_UNSUPPORTED_TIME_FORMAT;

            std::lock_guard lock(_lock);
            if (!_queue) return MF_E_SHUTDOWN;

            BOOL selected = FALSE;
            ComPtr<IMFStreamDescriptor> stream;
            HRESULT hr = descriptor->GetStreamDescriptorByIndex(0, &selected, &stream);
            if (FAILED(hr)) return hr;

            if (selected)
            {
                ComPtr<IMFMediaTypeHandler> handler;
                ComPtr<IMFMediaType> type;
                hr = stream->GetMediaTypeHandler(&handler);
                if (SUCCEEDED(hr)) hr = handler->GetCurrentMediaType(&type);
                if (FAILED(hr)) return hr;

                hr = _queue->QueueEventParamUnk(_started ? MEUpdatedStream : MENewStream, GUID_NULL, S_OK,
                    static_cast<IMFMediaStream*>(_stream.Get()));
                if (FAILED(hr)) return hr;
                hr = _stream->Start(type.Get());
                if (FAILED(hr)) return hr;
                _started = true;
            }

            PROPVARIANT time;
            PropVariantInit(&time);
            time.vt = VT_I8;
            time.hVal.QuadPart = MFGetSystemTime();
            hr = _queue->QueueEventParamVar(MESourceStarted, GUID_NULL, S_OK, &time);
            PropVariantClear(&time);
            return hr;
        }

        STDMETHODIMP Stop() override
        {
            std::lock_guard lock(_lock);
            if (!_queue) return MF_E_SHUTDOWN;
            _stream->Stop();
            return _queue->QueueEventParamVar(MESourceStopped, GUID_NULL, S_OK, nullptr);
        }

        STDMETHODIMP Pause() override { return MF_E_INVALID_STATE_TRANSITION; }

        STDMETHODIMP Shutdown() override
        {
            std::lock_guard lock(_lock);
            if (!_queue) return MF_E_SHUTDOWN;
            _queue->Shutdown();
            _queue.Reset();
            if (_stream) _stream->Shutdown();
            return S_OK;
        }

        STDMETHODIMP GetSourceAttributes(IMFAttributes** attributes) override
        {
            if (!attributes) return E_POINTER;
            std::lock_guard lock(_lock);
            if (!_queue) return MF_E_SHUTDOWN;
            return _attributes.CopyTo(attributes);
        }

        STDMETHODIMP GetStreamAttributes(DWORD id, IMFAttributes** attributes) override
        {
            if (!attributes) return E_POINTER;
            std::lock_guard lock(_lock);
            if (!_queue) return MF_E_SHUTDOWN;
            if (id != StreamId) return MF_E_INVALIDSTREAMNUMBER;
            return _stream->Descriptor()->QueryInterface(IID_PPV_ARGS(attributes));
        }

        STDMETHODIMP SetD3DManager(IUnknown*) override { return S_OK; }

        STDMETHODIMP GetService(REFGUID, REFIID, LPVOID* result) override
        {
            if (result) *result = nullptr;
            return MF_E_UNSUPPORTED_SERVICE;
        }

        STDMETHODIMP KsProperty(PKSPROPERTY property, ULONG propertyLength, LPVOID data, ULONG dataLength, ULONG* returned) override
        {
            if (returned) *returned = 0;
            if (!property || propertyLength < sizeof(KSPROPERTY)) return E_INVALIDARG;
            int id = ControlFor(*property);
            if (id < 0) return NotFound();
            std::lock_guard lock(_lock);
            if (!_stream) return MF_E_SHUTDOWN;
            return _stream->Control(static_cast<uint32_t>(id), property->Flags, data, dataLength, returned);
        }

        STDMETHODIMP KsMethod(PKSMETHOD, ULONG, LPVOID, ULONG, ULONG* returned) override
        {
            if (returned) *returned = 0;
            return NotFound();
        }

        STDMETHODIMP KsEvent(PKSEVENT, ULONG, LPVOID, ULONG, ULONG* returned) override
        {
            if (returned) *returned = 0;
            return NotFound();
        }

        STDMETHODIMP SetDefaultAllocator(DWORD id, IUnknown* allocator) override
        {
            if (id != StreamId) return MF_E_INVALIDSTREAMNUMBER;
            ComPtr<IMFVideoSampleAllocatorEx> video;
            if (allocator) allocator->QueryInterface(IID_PPV_ARGS(&video));
            _stream->SetAllocator(video.Get());
            return S_OK;
        }

        STDMETHODIMP GetAllocatorUsage(DWORD id, DWORD* inputId, MFSampleAllocatorUsage* usage) override
        {
            if (!inputId || !usage) return E_POINTER;
            if (id != StreamId) return MF_E_INVALIDSTREAMNUMBER;
            *inputId = id;
            *usage = MFSampleAllocatorUsage_UsesProvidedAllocator;
            return S_OK;
        }

    private:
        void AddSensorProfiles()
        {
            ComPtr<IMFSensorProfileCollection> collection;
            if (FAILED(MFCreateSensorProfileCollection(&collection))) return;

            ComPtr<IMFSensorProfile> legacy;
            if (SUCCEEDED(MFCreateSensorProfile(KSCAMERAPROFILE_Legacy, 0, nullptr, &legacy)))
            {
                legacy->AddProfileFilter(StreamId, L"((RES==;FRT<=30,1;SUT==))");
                collection->AddProfile(legacy.Get());
            }

            ComPtr<IMFSensorProfile> fast;
            if (SUCCEEDED(MFCreateSensorProfile(KSCAMERAPROFILE_HighFrameRate, 0, nullptr, &fast)))
            {
                fast->AddProfileFilter(StreamId, L"((RES==;FRT>=60,1;SUT==))");
                collection->AddProfile(fast.Get());
            }

            _attributes->SetUnknown(MF_DEVICEMFT_SENSORPROFILE_COLLECTION, collection.Get());
        }

        std::recursive_mutex _lock;
        ComPtr<IMFAttributes> _attributes;
        ComPtr<IMFMediaEventQueue> _queue;
        ComPtr<IMFPresentationDescriptor> _presentation;
        ComPtr<MediaStream> _stream;
        bool _started = false;
    };

#define VC_FORWARD_ATTRIBUTES(target) \
    STDMETHODIMP GetItem(REFGUID key, PROPVARIANT* item) override { return target->GetItem(key, item); } \
    STDMETHODIMP GetItemType(REFGUID key, MF_ATTRIBUTE_TYPE* type) override { return target->GetItemType(key, type); } \
    STDMETHODIMP CompareItem(REFGUID key, REFPROPVARIANT item, BOOL* result) override { return target->CompareItem(key, item, result); } \
    STDMETHODIMP Compare(IMFAttributes* other, MF_ATTRIBUTES_MATCH_TYPE type, BOOL* result) override { return target->Compare(other, type, result); } \
    STDMETHODIMP GetUINT32(REFGUID key, UINT32* item) override { return target->GetUINT32(key, item); } \
    STDMETHODIMP GetUINT64(REFGUID key, UINT64* item) override { return target->GetUINT64(key, item); } \
    STDMETHODIMP GetDouble(REFGUID key, double* item) override { return target->GetDouble(key, item); } \
    STDMETHODIMP GetGUID(REFGUID key, GUID* item) override { return target->GetGUID(key, item); } \
    STDMETHODIMP GetStringLength(REFGUID key, UINT32* length) override { return target->GetStringLength(key, length); } \
    STDMETHODIMP GetString(REFGUID key, LPWSTR item, UINT32 size, UINT32* length) override { return target->GetString(key, item, size, length); } \
    STDMETHODIMP GetAllocatedString(REFGUID key, LPWSTR* item, UINT32* length) override { return target->GetAllocatedString(key, item, length); } \
    STDMETHODIMP GetBlobSize(REFGUID key, UINT32* size) override { return target->GetBlobSize(key, size); } \
    STDMETHODIMP GetBlob(REFGUID key, UINT8* buffer, UINT32 size, UINT32* written) override { return target->GetBlob(key, buffer, size, written); } \
    STDMETHODIMP GetAllocatedBlob(REFGUID key, UINT8** buffer, UINT32* size) override { return target->GetAllocatedBlob(key, buffer, size); } \
    STDMETHODIMP GetUnknown(REFGUID key, REFIID riid, LPVOID* item) override { return target->GetUnknown(key, riid, item); } \
    STDMETHODIMP SetItem(REFGUID key, REFPROPVARIANT item) override { return target->SetItem(key, item); } \
    STDMETHODIMP DeleteItem(REFGUID key) override { return target->DeleteItem(key); } \
    STDMETHODIMP DeleteAllItems() override { return target->DeleteAllItems(); } \
    STDMETHODIMP SetUINT32(REFGUID key, UINT32 item) override { return target->SetUINT32(key, item); } \
    STDMETHODIMP SetUINT64(REFGUID key, UINT64 item) override { return target->SetUINT64(key, item); } \
    STDMETHODIMP SetDouble(REFGUID key, double item) override { return target->SetDouble(key, item); } \
    STDMETHODIMP SetGUID(REFGUID key, REFGUID item) override { return target->SetGUID(key, item); } \
    STDMETHODIMP SetString(REFGUID key, LPCWSTR item) override { return target->SetString(key, item); } \
    STDMETHODIMP SetBlob(REFGUID key, const UINT8* buffer, UINT32 size) override { return target->SetBlob(key, buffer, size); } \
    STDMETHODIMP SetUnknown(REFGUID key, IUnknown* item) override { return target->SetUnknown(key, item); } \
    STDMETHODIMP LockStore() override { return target->LockStore(); } \
    STDMETHODIMP UnlockStore() override { return target->UnlockStore(); } \
    STDMETHODIMP GetCount(UINT32* count) override { return target->GetCount(count); } \
    STDMETHODIMP GetItemByIndex(UINT32 index, GUID* key, PROPVARIANT* item) override { return target->GetItemByIndex(index, key, item); } \
    STDMETHODIMP CopyAllItems(IMFAttributes* destination) override { return target->CopyAllItems(destination); }

    class Activator final : public RuntimeClass<RuntimeClassFlags<ClassicCom>, ChainInterfaces<IMFActivate, IMFAttributes>>
    {
    public:
        Activator() { vc::AddObject(); }
        ~Activator() override { vc::ReleaseObject(); }

        HRESULT Initialize()
        {
            HRESULT hr = MFCreateAttributes(&_attributes, 4);
            if (SUCCEEDED(hr)) hr = _attributes->SetUINT32(MF_VIRTUALCAMERA_PROVIDE_ASSOCIATED_CAMERA_SOURCES, 1);
            if (SUCCEEDED(hr)) hr = _attributes->SetGUID(MFT_TRANSFORM_CLSID_Attribute, vc::CLSID_MediaSource);
            return hr;
        }

        VC_FORWARD_ATTRIBUTES(_attributes)

        STDMETHODIMP ActivateObject(REFIID riid, void** result) override
        {
            if (!result) return E_POINTER;
            *result = nullptr;
            std::lock_guard lock(_lock);
            if (!_source)
            {
                auto source = Make<MediaSource>();
                if (!source) return E_OUTOFMEMORY;
                HRESULT hr = source->Initialize(_attributes.Get());
                if (FAILED(hr)) return hr;
                _source = source;
            }
            return _source.CopyTo(riid, result);
        }

        STDMETHODIMP ShutdownObject() override
        {
            std::lock_guard lock(_lock);
            if (_source) _source->Shutdown();
            _source.Reset();
            return S_OK;
        }

        STDMETHODIMP DetachObject() override
        {
            std::lock_guard lock(_lock);
            _source.Reset();
            return S_OK;
        }

    private:
        std::mutex _lock;
        ComPtr<IMFAttributes> _attributes;
        ComPtr<MediaSource> _source;
    };
}

namespace vc
{
    HRESULT CreateMediaSourceActivate(REFIID riid, void** result)
    {
        auto activator = Make<Activator>();
        if (!activator) return E_OUTOFMEMORY;
        HRESULT hr = activator->Initialize();
        if (FAILED(hr)) return hr;
        return activator.CopyTo(riid, result);
    }
}
