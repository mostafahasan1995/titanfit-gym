using System.Net.Http;
using System.Windows.Media;
using Gym.Client;
using Gym.UI.Controls;

namespace Gym.UI;

/// <summary>Member and staff photos from the server, kept for the session (by URL; a new photo has a new URL).</summary>
public static class PhotoCache
{
    private const int MaxPhotos = 300;
    private static readonly Dictionary<string, ImageSource?> Photos = new(StringComparer.Ordinal);

    /// <summary>The photo at <paramref name="url"/>, or null when there is none or it cannot be loaded.</summary>
    public static async Task<ImageSource?> GetAsync(IGymApi api, string? url, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(api);
        if (string.IsNullOrEmpty(url))
        {
            return null;
        }

        if (Photos.TryGetValue(url, out var cached))
        {
            return cached;
        }

        try
        {
            var image = Images.FromBytes(await api.GetBytesAsync(url, ct).ConfigureAwait(true), 320);
            if (Photos.Count >= MaxPhotos)
            {
                Photos.Clear();
            }

            Photos[url] = image;
            return image;
        }
        catch (Exception ex) when (ex is GymApiException or HttpRequestException or TimeoutException)
        {
            return null;
        }
    }
}
