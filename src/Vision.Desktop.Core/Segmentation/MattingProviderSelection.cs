using Microsoft.ML.OnnxRuntime;

namespace Vision.Desktop.Core.Segmentation;

public static class MattingProviderSelection
{
    public static (T Session, string Provider) Create<T>(
        bool useGpu,
        string gpuProviderName,
        Func<T> createGpu,
        Func<T> createCpu)
    {
        if (useGpu)
        {
            try
            {
                return (createGpu(), gpuProviderName);
            }
            catch (Exception ex) when (ex is OnnxRuntimeException or EntryPointNotFoundException or DllNotFoundException or TypeInitializationException)
            {
                return (createCpu(), "CPU");
            }
        }

        return (createCpu(), "CPU");
    }
}
