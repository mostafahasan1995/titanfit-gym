namespace Gym.Client.Sample;

/// <summary>A signature drawn on the screen (a 240×80 PNG), for the sample's signed contracts and acceptances and the tests.</summary>
public static class SampleSignature
{
    private const string Base64 =
        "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" +
        "BJRU5ErkJggg==";

    /// <summary>A new copy of the PNG bytes.</summary>
    public static byte[] Png() => Convert.FromBase64String(Base64);
}
