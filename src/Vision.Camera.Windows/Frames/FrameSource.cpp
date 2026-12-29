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
        }
        else if (_receivedTick == 0 || GetTickCount64() - _receivedTick > StaleMs)
        {
            std::fill(_scaled.begin(), _scaled.end(), static_cast<uint8_t>(0));
            _scaledCurrent = false;
        }
        else if (!_scaledCurrent)
        {
            Scale(_received.data(), _receivedWidth, _receivedHeight, _scaled.data(), width, height);
            _scaledCurrent = true;
        }

        return _scaled.data();
    }
}
