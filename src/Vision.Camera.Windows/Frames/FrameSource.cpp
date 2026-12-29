#include "Frames/FrameSource.h"
#include "Frames/PixelFormats.h"

#include <algorithm>

namespace vc
{
    const uint8_t* FrameSource::Next(uint32_t width, uint32_t height)
    {
        if (_incoming.empty())
        {
            _incoming.resize(MaxFrameBytes);
            _received.resize(MaxFrameBytes);
        }

        bool sizeChanged = width != _scaledWidth || height != _scaledHeight;
        if (sizeChanged)
        {
            _scaled.resize(static_cast<size_t>(width) * height * 3);
            _scaledWidth = width;
            _scaledHeight = height;
            _scaledCurrent = false;
        }

        uint32_t receivedWidth = 0, receivedHeight = 0;
        if (_shared.Read(_incoming.data(), receivedWidth, receivedHeight))
        {
            _incoming.swap(_received);
            _receivedWidth = receivedWidth;
            _receivedHeight = receivedHeight;
            _receivedTick = GetTickCount64();
            Scale(_received.data(), receivedWidth, receivedHeight, _scaled.data(), width, height);
            _scaledCurrent = true;
            _showingPlaceholder = false;
        }
        else if (_receivedTick == 0 || GetTickCount64() - _receivedTick > StaleMs)
        {
            bool reloaded = RefreshPlaceholder();
            if (_placeholderWidth != 0)
            {
                if (!_showingPlaceholder || reloaded || !_scaledCurrent)
                    Scale(_placeholder.data(), _placeholderWidth, _placeholderHeight, _scaled.data(), width, height);
                _showingPlaceholder = true;
                _scaledCurrent = true;
            }
            else
            {
                std::fill(_scaled.begin(), _scaled.end(), static_cast<uint8_t>(0));
                _showingPlaceholder = false;
                _scaledCurrent = false;
            }
        }
        else if (!_scaledCurrent)
        {
            Scale(_received.data(), _receivedWidth, _receivedHeight, _scaled.data(), width, height);
            _scaledCurrent = true;
        }

        return _scaled.data();
    }

    bool FrameSource::RefreshPlaceholder()
    {
        uint64_t now = GetTickCount64();
        if (_placeholderChecked != 0 && now - _placeholderChecked < PlaceholderCheckMs) return false;
        _placeholderChecked = now;

        wchar_t path[MAX_PATH] = {};
        if (ExpandEnvironmentStringsW(PlaceholderPath, path, MAX_PATH) == 0) return false;

        WIN32_FILE_ATTRIBUTE_DATA info = {};
        if (!GetFileAttributesExW(path, GetFileExInfoStandard, &info))
        {
            bool had = _placeholderWidth != 0;
            _placeholderWidth = 0;
            _placeholderHeight = 0;
            return had;
        }
        if (_placeholderWidth != 0 && CompareFileTime(&info.ftLastWriteTime, &_placeholderTime) == 0) return false;

        HANDLE file = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
            nullptr, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, nullptr);
        if (file == INVALID_HANDLE_VALUE) return false;

        uint32_t header[4] = {};
        DWORD read = 0;
        bool ok = ReadFile(file, header, sizeof(header), &read, nullptr) && read == sizeof(header)
            && header[0] == PlaceholderMagic && header[1] > 0 && header[2] > 0
            && header[1] <= MaxWidth && header[2] <= MaxHeight;
        if (ok)
        {
            DWORD bytes = header[1] * header[2] * 3;
            _placeholder.resize(bytes);
            ok = ReadFile(file, _placeholder.data(), bytes, &read, nullptr) && read == bytes;
        }
        CloseHandle(file);

        if (!ok)
        {
            _placeholderWidth = 0;
            _placeholderHeight = 0;
            return false;
        }

        _placeholderWidth = header[1];
        _placeholderHeight = header[2];
        _placeholderTime = info.ftLastWriteTime;
        return true;
    }
}
