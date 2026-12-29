#include "Frames/PixelFormats.h"

#include <algorithm>

namespace vc
{
    namespace
    {
        inline uint8_t Clamp(int value)
        {
            return static_cast<uint8_t>(value < 0 ? 0 : value > 255 ? 255 : value);
        }
    }

    void Scale(const uint8_t* source, uint32_t sourceWidth, uint32_t sourceHeight,
        uint8_t* target, uint32_t targetWidth, uint32_t targetHeight)
    {
        if (sourceWidth == targetWidth && sourceHeight == targetHeight)
        {
            std::copy_n(source, static_cast<size_t>(sourceWidth) * sourceHeight * 3, target);
            return;
        }

        const uint32_t xStep = (sourceWidth << 16) / targetWidth;
        const uint32_t yStep = (sourceHeight << 16) / targetHeight;
        const size_t sourceStride = static_cast<size_t>(sourceWidth) * 3;

        for (uint32_t y = 0; y < targetHeight; y++)
        {
            uint32_t sy = y * yStep;
            uint32_t y0 = std::min(sy >> 16, sourceHeight - 1);
            uint32_t y1 = std::min(y0 + 1, sourceHeight - 1);
            uint32_t fy = (sy >> 8) & 0xFF;
            const uint8_t* row0 = source + y0 * sourceStride;
            const uint8_t* row1 = source + y1 * sourceStride;
            uint8_t* out = target + static_cast<size_t>(y) * targetWidth * 3;

            for (uint32_t x = 0; x < targetWidth; x++)
            {
                uint32_t sx = x * xStep;
                uint32_t x0 = std::min(sx >> 16, sourceWidth - 1);
                uint32_t x1 = std::min(x0 + 1, sourceWidth - 1);
                uint32_t fx = (sx >> 8) & 0xFF;
                for (uint32_t c = 0; c < 3; c++)
                {
                    uint32_t a = row0[x0 * 3 + c], b = row0[x1 * 3 + c];
                    uint32_t d = row1[x0 * 3 + c], e = row1[x1 * 3 + c];
                    uint32_t top = a * (256 - fx) + b * fx;
                    uint32_t bottom = d * (256 - fx) + e * fx;
                    *out++ = static_cast<uint8_t>((top * (256 - fy) + bottom * fy) >> 16);
                }
            }
        }
    }

    void ToNv12(const uint8_t* bgr, uint32_t width, uint32_t height, uint8_t* target, uint32_t pitch)
    {
        uint8_t* plane = target;
        uint8_t* chroma = target + static_cast<size_t>(pitch) * height;
        const size_t stride = static_cast<size_t>(width) * 3;

        for (uint32_t y = 0; y < height; y++)
        {
            const uint8_t* row = bgr + y * stride;
            uint8_t* luma = plane + static_cast<size_t>(y) * pitch;
            for (uint32_t x = 0; x < width; x++)
            {
                int b = row[x * 3], g = row[x * 3 + 1], r = row[x * 3 + 2];
                luma[x] = Clamp(((66 * r + 129 * g + 25 * b + 128) >> 8) + 16);
            }
        }

        for (uint32_t y = 0; y < height; y += 2)
        {
            const uint8_t* row0 = bgr + y * stride;
            const uint8_t* row1 = bgr + std::min(y + 1, height - 1) * stride;
            uint8_t* uv = chroma + static_cast<size_t>(y / 2) * pitch;
            for (uint32_t x = 0; x < width; x += 2)
            {
                uint32_t x1 = std::min(x + 1, width - 1);
                int b = row0[x * 3] + row0[x1 * 3] + row1[x * 3] + row1[x1 * 3];
                int g = row0[x * 3 + 1] + row0[x1 * 3 + 1] + row1[x * 3 + 1] + row1[x1 * 3 + 1];
                int r = row0[x * 3 + 2] + row0[x1 * 3 + 2] + row1[x * 3 + 2] + row1[x1 * 3 + 2];
                b = (b + 2) >> 2;
                g = (g + 2) >> 2;
                r = (r + 2) >> 2;
                uv[x] = Clamp(((-38 * r - 74 * g + 112 * b + 128) >> 8) + 128);
                uv[x + 1] = Clamp(((112 * r - 94 * g - 18 * b + 128) >> 8) + 128);
            }
        }
    }

    void ToRgb32(const uint8_t* bgr, uint32_t width, uint32_t height, uint8_t* target, int32_t pitch)
    {
        for (uint32_t y = 0; y < height; y++)
        {
            const uint8_t* row = bgr + static_cast<size_t>(y) * width * 3;
            uint8_t* out = target + static_cast<ptrdiff_t>(y) * pitch;
            for (uint32_t x = 0; x < width; x++)
            {
                out[x * 4] = row[x * 3];
                out[x * 4 + 1] = row[x * 3 + 1];
                out[x * 4 + 2] = row[x * 3 + 2];
                out[x * 4 + 3] = 255;
            }
        }
    }

    void ToRgb24BottomUp(const uint8_t* bgr, uint32_t width, uint32_t height, uint8_t* target)
    {
        const size_t stride = static_cast<size_t>(width) * 3;
        const size_t pitch = (stride + 3) & ~static_cast<size_t>(3);
        for (uint32_t y = 0; y < height; y++)
            std::copy_n(bgr + (height - 1 - y) * stride, stride, target + y * pitch);
    }
}
