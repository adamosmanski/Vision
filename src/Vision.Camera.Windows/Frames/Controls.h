#pragma once

#include <windows.h>
#include <cstdint>

namespace vc
{
    enum ControlId : uint32_t
    {
        ControlBrightness = 0,
        ControlContrast = 1,
        ControlWhiteBalance = 2,
        ControlZoom = 3,
        ControlPan = 4,
        ControlTilt = 5,
        ControlCount = 6,
    };

    struct ControlRange
    {
        LONG minimum;
        LONG maximum;
        LONG step;
        LONG standard;
    };

    inline constexpr ControlRange ControlRanges[ControlCount] = {
        { -100, 100, 1, 0 },
        { -100, 100, 1, 0 },
        { -100, 100, 1, 0 },
        { 100, 300, 1, 100 },
        { -100, 100, 1, 0 },
        { -100, 100, 1, 0 },
    };

    inline LONG ClampControl(uint32_t id, LONG value)
    {
        const auto& range = ControlRanges[id];
        return value < range.minimum ? range.minimum : value > range.maximum ? range.maximum : value;
    }
}
