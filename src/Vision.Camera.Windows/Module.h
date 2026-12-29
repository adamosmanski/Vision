#pragma once

#include <windows.h>

namespace vc
{
    inline constexpr CLSID CLSID_MediaSource = { 0xff19d663, 0x3054, 0x4957, { 0x9a, 0x94, 0xd6, 0x65, 0xe3, 0x11, 0xd4, 0xbf } };
    inline constexpr CLSID CLSID_Filter = { 0xe14aa957, 0xb678, 0x463a, { 0xa5, 0x46, 0x5f, 0x41, 0xdd, 0x68, 0xb8, 0xc8 } };
    inline constexpr wchar_t MediaSourceId[] = L"{FF19D663-3054-4957-9A94-D665E311D4BF}";

    HINSTANCE ModuleHandle();
    void AddObject();
    void ReleaseObject();

    bool IsMediaFoundationCameraSupported();

    HRESULT CreateMediaSourceActivate(REFIID riid, void** result);
    HRESULT CreateFilter(REFIID riid, void** result);
}
