#pragma once

#include <windows.h>
#include <string>

namespace vc
{
    std::wstring CurrentProcessName();

    std::wstring ProcessName(DWORD processId);

    std::wstring ProcessNameFromPath(const std::wstring& path);
}
