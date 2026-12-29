#pragma once

#include <cstdint>
#include <vector>

#include "Frames/SharedFrame.h"

namespace vc
{
    class FrameSource
    {
    public:
        explicit FrameSource(SharedFrame& shared) : _shared(shared) {}

        const uint8_t* Next(uint32_t width, uint32_t height);

    private:
        bool RefreshPlaceholder();

        SharedFrame& _shared;
        std::vector<uint8_t> _incoming;
        std::vector<uint8_t> _received;
        uint32_t _receivedWidth = 0;
        uint32_t _receivedHeight = 0;
        uint64_t _receivedTick = 0;
        uint32_t _scaledWidth = 0;
        uint32_t _scaledHeight = 0;
        bool _scaledCurrent = false;
        std::vector<uint8_t> _placeholder;
        uint32_t _placeholderWidth = 0;
        uint32_t _placeholderHeight = 0;
        FILETIME _placeholderTime = {};
        uint64_t _placeholderChecked = 0;
        bool _showingPlaceholder = false;
        std::vector<uint8_t> _scaled;
    };
}
