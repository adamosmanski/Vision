#include "Module.h"
#include "Frames/SharedFrame.h"

#include <dshow.h>
#include <new>
#include <string>

namespace
{
    HINSTANCE g_module = nullptr;
    volatile LONG g_objects = 0;
    volatile LONG g_locks = 0;

    using CreateFunction = HRESULT (*)(REFIID, void**);

    class ClassFactory final : public IClassFactory
    {
    public:
        explicit ClassFactory(CreateFunction create) : _create(create) { vc::AddObject(); }
        ~ClassFactory() { vc::ReleaseObject(); }

        STDMETHODIMP QueryInterface(REFIID riid, void** result) override
        {
            if (!result) return E_POINTER;
            if (riid == IID_IUnknown || riid == IID_IClassFactory)
            {
                *result = static_cast<IClassFactory*>(this);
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

        STDMETHODIMP CreateInstance(IUnknown* outer, REFIID riid, void** result) override
        {
            if (!result) return E_POINTER;
            *result = nullptr;
            if (outer) return CLASS_E_NOAGGREGATION;
            return _create(riid, result);
        }

        STDMETHODIMP LockServer(BOOL lock) override
        {
            if (lock) InterlockedIncrement(&g_locks);
            else InterlockedDecrement(&g_locks);
            return S_OK;
        }

    private:
        volatile ULONG _refs = 1;
        CreateFunction _create;
    };

    std::wstring ModulePath()
    {
        std::wstring path(MAX_PATH, L'\0');
        for (;;)
        {
            DWORD length = GetModuleFileNameW(g_module, path.data(), static_cast<DWORD>(path.size()));
            if (length == 0) return {};
            if (length < path.size())
            {
                path.resize(length);
                return path;
            }
            path.resize(path.size() * 2);
        }
    }

    std::wstring ClsidKey(REFCLSID clsid)
    {
        wchar_t text[64] = {};
        if (StringFromGUID2(clsid, text, 64) == 0) return {};
        return std::wstring(L"Software\\Classes\\CLSID\\") + text;
    }

    HRESULT SetValue(const std::wstring& key, const wchar_t* name, const std::wstring& value)
    {
        LSTATUS status = RegSetKeyValueW(HKEY_LOCAL_MACHINE, key.c_str(), name, REG_SZ, value.c_str(),
            static_cast<DWORD>((value.size() + 1) * sizeof(wchar_t)));
        return HRESULT_FROM_WIN32(status);
    }

    HRESULT RegisterServer(REFCLSID clsid, const std::wstring& path)
    {
        std::wstring key = ClsidKey(clsid);
        if (key.empty()) return E_UNEXPECTED;
        HRESULT hr = SetValue(key, nullptr, vc::FriendlyName);
        if (SUCCEEDED(hr)) hr = SetValue(key + L"\\InprocServer32", nullptr, path);
        if (SUCCEEDED(hr)) hr = SetValue(key + L"\\InprocServer32", L"ThreadingModel", L"Both");
        return hr;
    }

    void UnregisterServer(REFCLSID clsid)
    {
        std::wstring key = ClsidKey(clsid);
        if (!key.empty()) RegDeleteTreeW(HKEY_LOCAL_MACHINE, key.c_str());
    }

    HRESULT WithFilterMapper(bool add)
    {
        HRESULT init = CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
        IFilterMapper2* mapper = nullptr;
        HRESULT hr = CoCreateInstance(CLSID_FilterMapper2, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&mapper));
        if (SUCCEEDED(hr))
        {
            if (add)
            {
                REGPINTYPES type = { &MEDIATYPE_Video, &MEDIASUBTYPE_RGB24 };
                REGFILTERPINS2 pin = {};
                pin.dwFlags = 0;
                pin.cInstances = 1;
                pin.nMediaTypes = 1;
                pin.lpMediaType = &type;
                pin.clsPinCategory = &PIN_CATEGORY_CAPTURE;

                REGFILTER2 filter = {};
                filter.dwVersion = 2;
                filter.dwMerit = MERIT_DO_NOT_USE;
                filter.cPins2 = 1;
                filter.rgPins2 = &pin;

                hr = mapper->RegisterFilter(vc::CLSID_Filter, vc::FriendlyName, nullptr,
                    &CLSID_VideoInputDeviceCategory, vc::FriendlyName, &filter);
            }
            else
            {
                mapper->UnregisterFilter(&CLSID_VideoInputDeviceCategory, vc::FriendlyName, vc::CLSID_Filter);
            }
            mapper->Release();
        }
        if (SUCCEEDED(init)) CoUninitialize();
        return hr;
    }
}

namespace vc
{
    HINSTANCE ModuleHandle() { return g_module; }

    void AddObject() { InterlockedIncrement(&g_objects); }

    void ReleaseObject() { InterlockedDecrement(&g_objects); }

    bool IsMediaFoundationCameraSupported()
    {
        HMODULE library = LoadLibraryExW(L"mfsensorgroup.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32);
        if (!library) return false;
        bool supported = GetProcAddress(library, "MFCreateVirtualCamera") != nullptr;
        FreeLibrary(library);
        return supported;
    }
}

BOOL APIENTRY DllMain(HMODULE module, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH)
    {
        g_module = module;
        DisableThreadLibraryCalls(module);
    }
    return TRUE;
}

_Check_return_
STDAPI DllGetClassObject(_In_ REFCLSID clsid, _In_ REFIID riid, _Outptr_ LPVOID FAR* result)
{
    if (!result) return E_POINTER;
    *result = nullptr;

    CreateFunction create = nullptr;
    if (clsid == vc::CLSID_MediaSource) create = vc::CreateMediaSourceActivate;
    else if (clsid == vc::CLSID_Filter) create = vc::CreateFilter;
    else return CLASS_E_CLASSNOTAVAILABLE;

    auto* factory = new (std::nothrow) ClassFactory(create);
    if (!factory) return E_OUTOFMEMORY;
    HRESULT hr = factory->QueryInterface(riid, result);
    factory->Release();
    return hr;
}

__control_entrypoint(DllExport)
STDAPI DllCanUnloadNow()
{
    return g_objects == 0 && g_locks == 0 ? S_OK : S_FALSE;
}

STDAPI DllRegisterServer()
{
    std::wstring path = ModulePath();
    if (path.empty()) return HRESULT_FROM_WIN32(GetLastError());

    HRESULT hr = RegisterServer(vc::CLSID_MediaSource, path);
    if (SUCCEEDED(hr)) hr = RegisterServer(vc::CLSID_Filter, path);
    if (SUCCEEDED(hr)) hr = WithFilterMapper(true);
    return hr;
}

STDAPI DllUnregisterServer()
{
    WithFilterMapper(false);
    UnregisterServer(vc::CLSID_Filter);
    UnregisterServer(vc::CLSID_MediaSource);
    return S_OK;
}
