#include "Module.h"
#include "Frames/ProcessName.h"
#include "Frames/SharedFrame.h"

#include <mfapi.h>
#include <mfidl.h>
#include <mfvirtualcamera.h>
#include <ks.h>
#include <ksmedia.h>

#include <atomic>
#include <functional>
#include <algorithm>
#include <chrono>
#include <condition_variable>
#include <mutex>
#include <new>
#include <string>
#include <thread>
#include <vector>

#include <wrl.h>

namespace
{
    using Microsoft::WRL::ClassicCom;
    using Microsoft::WRL::ComPtr;
    using Microsoft::WRL::Make;
    using Microsoft::WRL::RuntimeClass;
    using Microsoft::WRL::RuntimeClassFlags;

    using CreateActivityMonitor = HRESULT(WINAPI*)(IMFSensorActivitiesReportCallback*, IMFSensorActivityMonitor**);

    class ActivityCallback final : public RuntimeClass<RuntimeClassFlags<ClassicCom>, IMFSensorActivitiesReportCallback>
    {
    public:
        explicit ActivityCallback(std::function<void(std::vector<std::wstring>)> report) : _report(std::move(report)) {}

        STDMETHODIMP OnActivitiesReport(IMFSensorActivitiesReport* report) override
        {
            std::vector<std::wstring> names;
            ULONG devices = 0;
            if (report && SUCCEEDED(report->GetCount(&devices)))
            {
                const DWORD own = GetCurrentProcessId();
                const size_t prefix = wcslen(vc::FriendlyName);
                for (ULONG i = 0; i < devices; i++)
                {
                    ComPtr<IMFSensorActivityReport> device;
                    if (FAILED(report->GetActivityReport(i, &device))) continue;

                    wchar_t name[256] = {};
                    ULONG written = 0;
                    if (FAILED(device->GetFriendlyName(name, 256, &written)) || _wcsnicmp(name, vc::FriendlyName, prefix) != 0)
                        continue;

                    ULONG processes = 0;
                    if (FAILED(device->GetProcessCount(&processes))) continue;
                    for (ULONG j = 0; j < processes; j++)
                    {
                        ComPtr<IMFSensorProcessActivity> activity;
                        if (FAILED(device->GetProcessActivity(j, &activity))) continue;
                        BOOL streaming = FALSE;
                        ULONG processId = 0;
                        if (FAILED(activity->GetStreamingState(&streaming)) || !streaming) continue;
                        if (FAILED(activity->GetProcessId(&processId)) || processId == own) continue;
                        std::wstring process = vc::ProcessName(processId);
                        if (!process.empty() && std::find(names.begin(), names.end(), process) == names.end())
                            names.push_back(process);
                    }
                }
            }
            _report(std::move(names));
            return S_OK;
        }

    private:
        std::function<void(std::vector<std::wstring>)> _report;
    };

    using CreateVirtualCamera = HRESULT(WINAPI*)(MFVirtualCameraType, MFVirtualCameraLifetime, MFVirtualCameraAccess,
        LPCWSTR, LPCWSTR, const GUID*, ULONG, IMFVirtualCamera**);

    enum class Kind : int
    {
        None = 0,
        MediaFoundation = 1,
        DirectShow = 2,
    };

    class Sender
    {
    public:
        Sender(uint32_t width, uint32_t height, uint32_t fps) : _width(width), _height(height), _fps(fps) {}

        ~Sender()
        {
            {
                std::lock_guard lock(_stateLock);
                _stopping = true;
            }
            _changed.notify_all();
            if (_worker.joinable()) _worker.join();
        }

        bool Start()
        {
            if (!_local.Create(vc::LocalMapping)) return false;

            if (!vc::IsMediaFoundationCameraSupported())
            {
                _kind = Kind::DirectShow;
                return true;
            }

            _worker = std::thread([this] { Run(); });
            std::unique_lock lock(_stateLock);
            _changed.wait_for(lock, std::chrono::seconds(10), [this] { return _ready; });
            if (_kind == Kind::None) _kind = Kind::DirectShow;
            return true;
        }

        void Send(const uint8_t* bgr)
        {
            _local.Write(bgr, _width, _height, _fps);

            uint64_t now = GetTickCount64();
            if (!_global.IsOpen() && now - _lastOpenAttempt > 500)
            {
                _lastOpenAttempt = now;
                _global.Open(vc::GlobalMapping);
            }
            if (_global.IsOpen())
                _global.Write(bgr, _width, _height, _fps);
        }

        bool IsConnected() const { return _local.HasReader() || _global.HasReader(); }

        void SetControls(const LONG* values, uint32_t count)
        {
            _local.PublishControls(values, count);
            if (_global.IsOpen()) _global.PublishControls(values, count);
        }

        uint32_t TakeControlRequests(LONG* values, uint32_t count)
        {
            uint32_t mask = _local.TakeRequests(values, count);
            if (_global.IsOpen()) mask |= _global.TakeRequests(values, count);
            return mask;
        }

        int Clients(wchar_t* buffer, int length)
        {
            if (!buffer || length <= 0) return 0;
            std::vector<std::wstring> names;
            wchar_t own[vc::ReaderNameLength] = {};
            if (_local.ReaderName(own, vc::ReaderNameLength) > 0) names.push_back(own);
            {
                std::lock_guard lock(_clientsLock);
                for (const auto& name : _mediaClients)
                    if (std::find(names.begin(), names.end(), name) == names.end())
                        names.push_back(name);
            }

            std::wstring joined;
            for (const auto& name : names)
            {
                if (!joined.empty()) joined += L'\n';
                joined += name;
            }
            if (wcsncpy_s(buffer, static_cast<size_t>(length), joined.c_str(), _TRUNCATE) == EINVAL) return 0;
            return static_cast<int>(wcslen(buffer));
        }

        int ClientName(wchar_t* buffer, int length) const
        {
            if (!buffer || length <= 0) return 0;
            buffer[0] = L'\0';
            return static_cast<int>(_local.ReaderName(buffer, static_cast<size_t>(length)));
        }

        Kind GetKind() const { return _kind; }

    private:
        void Run()
        {
            HRESULT com = CoInitializeEx(nullptr, COINIT_MULTITHREADED);
            HRESULT mf = MFStartup(MF_VERSION, MFSTARTUP_LITE);
            IMFVirtualCamera* camera = nullptr;

            HMODULE library = LoadLibraryExW(L"mfsensorgroup.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32);
            auto create = library ? reinterpret_cast<CreateVirtualCamera>(GetProcAddress(library, "MFCreateVirtualCamera")) : nullptr;
            if (create && SUCCEEDED(mf))
            {
                const GUID categories[] = { KSCATEGORY_VIDEO_CAMERA };
                HRESULT hr = create(MFVirtualCameraType_SoftwareCameraSource, MFVirtualCameraLifetime_Session,
                    MFVirtualCameraAccess_CurrentUser, vc::FriendlyName, vc::MediaSourceId, categories, 1, &camera);
                if (SUCCEEDED(hr)) hr = camera->Start(nullptr);
                if (FAILED(hr) && camera)
                {
                    camera->Shutdown();
                    camera->Release();
                    camera = nullptr;
                }
            }

            IMFSensorActivityMonitor* monitor = nullptr;
            if (camera && library)
            {
                auto createMonitor = reinterpret_cast<CreateActivityMonitor>(GetProcAddress(library, "MFCreateSensorActivityMonitor"));
                auto callback = Make<ActivityCallback>([this](std::vector<std::wstring> names)
                {
                    std::lock_guard lock(_clientsLock);
                    _mediaClients = std::move(names);
                });
                if (createMonitor && callback && SUCCEEDED(createMonitor(callback.Get(), &monitor)) && FAILED(monitor->Start()))
                {
                    monitor->Release();
                    monitor = nullptr;
                }
            }

            {
                std::lock_guard lock(_stateLock);
                if (camera) _kind = Kind::MediaFoundation;
                _ready = true;
            }
            _changed.notify_all();

            {
                std::unique_lock lock(_stateLock);
                _changed.wait(lock, [this] { return _stopping; });
            }

            if (monitor)
            {
                monitor->Stop();
                monitor->Release();
            }

            if (camera)
            {
                camera->Stop();
                camera->Remove();
                camera->Shutdown();
                camera->Release();
            }
            if (library) FreeLibrary(library);
            if (SUCCEEDED(mf)) MFShutdown();
            if (SUCCEEDED(com)) CoUninitialize();
        }

        const uint32_t _width;
        const uint32_t _height;
        const uint32_t _fps;
        vc::SharedFrame _local;
        vc::SharedFrame _global;
        uint64_t _lastOpenAttempt = 0;
        std::thread _worker;
        std::mutex _stateLock;
        std::condition_variable _changed;
        bool _ready = false;
        bool _stopping = false;
        std::atomic<Kind> _kind = Kind::None;
        std::mutex _clientsLock;
        std::vector<std::wstring> _mediaClients;
    };
}

extern "C"
{
    __declspec(dllexport) void* __cdecl vcCreateCamera(int width, int height, float framerate)
    {
        if (width <= 0 || height <= 0 || static_cast<uint32_t>(width) > vc::MaxWidth || static_cast<uint32_t>(height) > vc::MaxHeight)
            return nullptr;

        auto* sender = new (std::nothrow) Sender(static_cast<uint32_t>(width), static_cast<uint32_t>(height),
            static_cast<uint32_t>(framerate + 0.5f));
        if (!sender) return nullptr;
        if (!sender->Start())
        {
            delete sender;
            return nullptr;
        }
        return sender;
    }

    __declspec(dllexport) void __cdecl vcDeleteCamera(void* camera)
    {
        delete static_cast<Sender*>(camera);
    }

    __declspec(dllexport) void __cdecl vcSendFrame(void* camera, const uint8_t* bgr)
    {
        if (camera && bgr) static_cast<Sender*>(camera)->Send(bgr);
    }

    __declspec(dllexport) bool __cdecl vcIsConnected(void* camera)
    {
        return camera && static_cast<Sender*>(camera)->IsConnected();
    }

    __declspec(dllexport) void __cdecl vcSetControls(void* camera, const int* values, int count)
    {
        if (!camera || !values || count <= 0) return;
        LONG copy[vc::ControlCount] = {};
        uint32_t n = static_cast<uint32_t>(count) < vc::ControlCount ? static_cast<uint32_t>(count) : vc::ControlCount;
        for (uint32_t i = 0; i < n; i++) copy[i] = values[i];
        static_cast<Sender*>(camera)->SetControls(copy, n);
    }

    __declspec(dllexport) int __cdecl vcTakeControlRequests(void* camera, int* values, int count)
    {
        if (!camera || !values || count <= 0) return 0;
        LONG copy[vc::ControlCount] = {};
        uint32_t n = static_cast<uint32_t>(count) < vc::ControlCount ? static_cast<uint32_t>(count) : vc::ControlCount;
        uint32_t mask = static_cast<Sender*>(camera)->TakeControlRequests(copy, n);
        for (uint32_t i = 0; i < n; i++)
            if (mask & (1u << i)) values[i] = copy[i];
        return static_cast<int>(mask);
    }

    __declspec(dllexport) int __cdecl vcGetClients(void* camera, wchar_t* buffer, int length)
    {
        return camera ? static_cast<Sender*>(camera)->Clients(buffer, length) : 0;
    }

    __declspec(dllexport) int __cdecl vcGetClientName(void* camera, wchar_t* buffer, int length)
    {
        return camera ? static_cast<Sender*>(camera)->ClientName(buffer, length) : 0;
    }

    __declspec(dllexport) int __cdecl vcGetKind(void* camera)
    {
        return camera ? static_cast<int>(static_cast<Sender*>(camera)->GetKind()) : 0;
    }
}
