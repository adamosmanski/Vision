#include "Frames/ProcessName.h"

#include <vector>

#pragma comment(lib, "version.lib")

namespace vc
{
    namespace
    {
        std::wstring Description(const std::wstring& path)
        {
            DWORD ignored = 0;
            DWORD size = GetFileVersionInfoSizeW(path.c_str(), &ignored);
            if (size == 0) return {};

            std::vector<BYTE> data(size);
            if (!GetFileVersionInfoW(path.c_str(), 0, size, data.data())) return {};

            struct Translation
            {
                WORD language;
                WORD codePage;
            };
            Translation* translations = nullptr;
            UINT length = 0;
            if (!VerQueryValueW(data.data(), L"\\VarFileInfo\\Translation", reinterpret_cast<void**>(&translations), &length)
                || length < sizeof(Translation))
                return {};

            for (const wchar_t* field : { L"FileDescription", L"ProductName" })
            {
                wchar_t key[128] = {};
                swprintf_s(key, L"\\StringFileInfo\\%04x%04x\\%s", translations[0].language, translations[0].codePage, field);
                wchar_t* value = nullptr;
                UINT valueLength = 0;
                if (VerQueryValueW(data.data(), key, reinterpret_cast<void**>(&value), &valueLength) && value && valueLength > 1)
                    return value;
            }
            return {};
        }
    }

    std::wstring CurrentProcessName()
    {
        std::wstring path(MAX_PATH, L'\0');
        DWORD length = GetModuleFileNameW(nullptr, path.data(), static_cast<DWORD>(path.size()));
        if (length == 0 || length >= path.size()) return {};
        path.resize(length);
        return ProcessNameFromPath(path);
    }

    std::wstring ProcessName(DWORD processId)
    {
        HANDLE process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, processId);
        if (!process) return {};
        std::wstring path(1024, L'\0');
        DWORD length = static_cast<DWORD>(path.size());
        BOOL ok = QueryFullProcessImageNameW(process, 0, path.data(), &length);
        CloseHandle(process);
        if (!ok || length == 0) return {};
        path.resize(length);
        return ProcessNameFromPath(path);
    }

    std::wstring ProcessNameFromPath(const std::wstring& path)
    {
        std::wstring description = Description(path);
        if (!description.empty()) return description;

        size_t slash = path.find_last_of(L"\\/");
        std::wstring name = slash == std::wstring::npos ? path : path.substr(slash + 1);
        size_t dot = name.find_last_of(L'.');
        return dot == std::wstring::npos ? name : name.substr(0, dot);
    }
}
