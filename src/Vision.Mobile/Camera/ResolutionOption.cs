using System;
using System.Collections.Generic;
using System.Text;

namespace Vision.Mobile.Camera;

public sealed record ResolutionOption(int Width, int Height)
{
    public override string ToString() => $"{Width}×{Height}";
}
