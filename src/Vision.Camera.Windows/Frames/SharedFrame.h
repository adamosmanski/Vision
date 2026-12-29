#pragma once

#include <windows.h>
#include <cstdint>
#include <cstring>
#include <cwchar>
#include <iterator>

namespace vc
{
    inline constexpr wchar_t FriendlyName[] = L"Vision Virtual Camera";
    inline constexpr wchar_t LocalMapping[] = L"Local\\VisionCamera";
    inline constexpr wchar_t GlobalMapping[] = L"Global\\VisionCamera";

    inline constexpr uint32_t Magic = 0x4D435356;
    inline constexpr uint32_t Version = 2;
    inline constexpr uint32_t ReaderNameLength = 64;
    inline constexpr uint32_t MaxWidth = 1920;
    inline constexpr uint32_t MaxHeight = 1080;
    inline constexpr uint32_t MaxFrameBytes = MaxWidth * MaxHeight * 3;
    inline constexpr size_t HeaderBytes = 256;
    inline constexpr size_t MappingBytes = HeaderBytes + MaxFrameBytes;
    inline constexpr uint64_t StaleMs = 1500;
    inline constexpr wchar_t PlaceholderPath[] = L"%ProgramData%\\Vision\\VisionCamera\\placeholder.bgr";
    inline constexpr uint32_t PlaceholderMagic = 0x48504356;
    inline constexpr uint64_t PlaceholderCheckMs = 5000;

    struct Header
    {
        uint32_t magic;
        uint32_t version;
        uint32_t width;
        uint32_t height;
        uint32_t fps;
        volatile LONG sequence;
        volatile LONG64 frameTick;
        volatile LONG64 readerTick;
        wchar_t readerName[ReaderNameLength];
    };

    static_assert(sizeof(Header) <= HeaderBytes);

    struct VideoFormat
    {
        uint32_t width;
        uint32_t height;
        uint32_t fps;
    };

    inline constexpr VideoFormat Formats[] = {
        { 1280, 720, 30 },
        { 1920, 1080, 30 },
        { 1280, 720, 60 },
        { 1920, 1080, 60 },
    };

    inline constexpr uint32_t FormatCount = static_cast<uint32_t>(std::size(Formats));

    class SharedFrame
    {
    public:
        SharedFrame() = default;
        SharedFrame(const SharedFrame&) = delete;
        SharedFrame& operator=(const SharedFrame&) = delete;
        ~SharedFrame() { Close(); }

        bool Create(const wchar_t* name, SECURITY_ATTRIBUTES* security = nullptr)
        {
            Close();
            _mapping = CreateFileMappingW(INVALID_HANDLE_VALUE, security, PAGE_READWRITE,
                static_cast<DWORD>(static_cast<uint64_t>(MappingBytes) >> 32), static_cast<DWORD>(MappingBytes), name);
            if (!_mapping) return false;
            bool existed = GetLastError() == ERROR_ALREADY_EXISTS;
            if (!Map()) return false;
            if (!existed || _header->magic != Magic)
            {
                _header->width = 0;
                _header->height = 0;
                _header->fps = 0;
                _header->sequence = 0;
                _header->frameTick = 0;
                _header->readerTick = 0;
                _header->readerName[0] = L'\0';
                _header->version = Version;
                MemoryBarrier();
                _header->magic = Magic;
            }
            return true;
        }

        bool Open(const wchar_t* name)
        {
            Close();
            _mapping = OpenFileMappingW(FILE_MAP_READ | FILE_MAP_WRITE, FALSE, name);
            if (!_mapping) return false;
            if (!Map() || _header->magic != Magic || _header->version != Version)
            {
                Close();
                return false;
            }
            return true;
        }

        void Close()
        {
            if (_view) UnmapViewOfFile(_view);
            if (_mapping) CloseHandle(_mapping);
            _view = nullptr;
            _mapping = nullptr;
            _header = nullptr;
        }

        bool IsOpen() const { return _header != nullptr; }

        void Write(const uint8_t* bgr, uint32_t width, uint32_t height, uint32_t fps)
        {
            if (!_header || width > MaxWidth || height > MaxHeight) return;
            InterlockedIncrement(&_header->sequence);
            _header->width = width;
            _header->height = height;
            _header->fps = fps;
            std::memcpy(Pixels(), bgr, static_cast<size_t>(width) * height * 3);
            MemoryBarrier();
            InterlockedIncrement(&_header->sequence);
            InterlockedExchange64(&_header->frameTick, static_cast<LONG64>(GetTickCount64()));
        }

        bool Read(uint8_t* target, uint32_t& width, uint32_t& height)
        {
            if (!_header) return false;
            InterlockedExchange64(&_header->readerTick, static_cast<LONG64>(GetTickCount64()));

            uint64_t written = static_cast<uint64_t>(_header->frameTick);
            if (written == 0 || GetTickCount64() - written > StaleMs) return false;

            for (int attempt = 0; attempt < 3; attempt++)
            {
                LONG before = _header->sequence;
                if (before & 1)
                {
                    YieldProcessor();
                    continue;
                }
                MemoryBarrier();
                uint32_t w = _header->width, h = _header->height;
                if (w == 0 || h == 0 || w > MaxWidth || h > MaxHeight) return false;
                std::memcpy(target, Pixels(), static_cast<size_t>(w) * h * 3);
                MemoryBarrier();
                if (_header->sequence == before)
                {
                    width = w;
                    height = h;
                    return true;
                }
            }
            return false;
        }

        void SetReaderName(const wchar_t* name)
        {
            if (!_header || !name) return;
            wchar_t copy[ReaderNameLength] = {};
            wcsncpy_s(copy, name, _TRUNCATE);
            std::memcpy(_header->readerName, copy, sizeof(copy));
        }

        size_t ReaderName(wchar_t* target, size_t length) const
        {
            if (!_header || !target || length == 0 || !HasReader()) return 0;
            wchar_t copy[ReaderNameLength] = {};
            std::memcpy(copy, _header->readerName, sizeof(copy));
            copy[ReaderNameLength - 1] = L'\0';
            if (wcsncpy_s(target, length, copy, _TRUNCATE) == EINVAL) return 0;
            return wcslen(target);
        }

        bool HasReader() const
        {
            if (!_header) return false;
            uint64_t seen = static_cast<uint64_t>(_header->readerTick);
            return seen != 0 && GetTickCount64() - seen < StaleMs;
        }

    private:
        bool Map()
        {
            _view = MapViewOfFile(_mapping, FILE_MAP_READ | FILE_MAP_WRITE, 0, 0, MappingBytes);
            if (!_view)
            {
                Close();
                return false;
            }
            _header = static_cast<Header*>(_view);
            return true;
        }

        uint8_t* Pixels() { return static_cast<uint8_t*>(_view) + HeaderBytes; }

        HANDLE _mapping = nullptr;
        void* _view = nullptr;
        Header* _header = nullptr;
    };
}
