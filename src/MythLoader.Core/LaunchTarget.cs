namespace MythLoader.Core;

public static class LaunchTarget
{
    public const string Xbox = "xbox-pc";
    public const string Steam = "steam";
    public const string Manual = "manual";

    public static bool IsSupported(string target) => target is Xbox or Steam or Manual;

    public static void Validate(string target, int holdSeconds)
    {
        if (!IsSupported(target))
            throw new InvalidDataException("Unsupported launch target.");
        if (holdSeconds is < 0 or > Preloader.MaxHoldSeconds)
            throw new InvalidDataException("Hold time must be 0–180 seconds.");
        if (target == Manual && holdSeconds == 0)
            throw new InvalidDataException("Manual launch requires a hold of 1–180 seconds.");
    }
}
