using System.IO;

namespace Vision.Desktop.Core;

public static class AppPaths
{
    private static string Assets { get; } = new[]
    {
        Path.Combine(AppContext.BaseDirectory, "..", "Resources", "Assets"),
        Path.Combine(AppContext.BaseDirectory, "Assets"),
    }.FirstOrDefault(Directory.Exists) ?? Path.Combine(AppContext.BaseDirectory, "Assets");

    public static string MattingModel => Path.Combine(Assets, "Models", "rvm_mobilenetv3_fp32.onnx");

    public static string CoreMlMattingModel => Path.Combine(Assets, "Models", "rvm_mobilenetv3_fp32_coreml.onnx");

    public static string PalmModel => Path.Combine(Assets, "Models", "palm_detection_full_inf_post_192x192.onnx");

    public static string HandLandmarkModel => Path.Combine(Assets, "Models", "hand_landmark_sparse_Nx3x224x224.onnx");

    public static string BuiltInBackgrounds => Path.Combine(Assets, "Backgrounds");

    public static string UserData => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vision");

    public static string UserBackgrounds => Path.Combine(UserData, "Backgrounds");

    public static string SettingsFile => Path.Combine(UserData, "settings.json");

    public static string Logs => Path.Combine(UserData, "Logs");

    public static string Version { get; } = System.Reflection.Assembly.GetEntryAssembly()?
        .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
        .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion.Split('+')[0] ?? "unknown";
}