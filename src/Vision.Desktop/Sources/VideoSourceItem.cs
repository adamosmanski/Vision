namespace Vision.Desktop.Sources;

public sealed record VideoSourceItem(string Id, string Name, bool IsPhone)
{
    public const string PhoneId = "phone";

    public static VideoSourceItem Phone { get; } = new(PhoneId, "Telefon (Wi-Fi)", true);
}
