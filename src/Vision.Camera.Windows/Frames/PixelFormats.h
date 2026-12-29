#pragma once

#include <cstdint>

namespace vc
{
    void Scale(const uint8_t* source, uint32_t sourceWidth, uint32_t sourceHeight,
        uint8_t* target, uint32_t targetWidth, uint32_t targetHeight);

    void ToNv12(const uint8_t* bgr, uint32_t width, uint32_t height, uint8_t* target, uint32_t pitch);

    void ToRgb32(const uint8_t* bgr, uint32_t width, uint32_t height, uint8_t* target, int32_t pitch);

    void ToRgb24BottomUp(const uint8_t* bgr, uint32_t width, uint32_t height, uint8_t* target);
}
