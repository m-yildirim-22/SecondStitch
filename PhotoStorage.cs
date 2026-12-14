using System.Net.Http.Headers;
using System.Text.RegularExpressions;

public interface IPhotoStorage
{
    Task<string> SaveAsync(string name, byte[] jpeg, CancellationToken cancellation);
}

public sealed class LocalStorage : IPhotoStorage
{
    public async Task<string> SaveAsync(string name, byte[] jpeg, CancellationToken cancellation)
    {
        Directory.CreateDirectory("wwwroot/uploads");
        await File.WriteAllBytesAsync(Path.Combine("wwwroot/uploads", name), jpeg, cancellation);
        return "/uploads/" + name;
    }
}

public sealed class StorageSettings
{
    public string Endpoint { get; }
    public string Key { get; }
    public string Bucket { get; }

    public StorageSettings(string url, string key, string bucket)
    {
        if (!Regex.IsMatch(url, @"\Ahttps://[a-z0-9-]+\.supabase\.co/?\z") ||
            !Regex.IsMatch(bucket, @"\A[a-z0-9][a-z0-9_-]{0,62}\z"))
            throw new InvalidOperationException("Check SUPABASE_URL and SUPABASE_BUCKET.");
        Endpoint = url.TrimEnd('/') + "/storage/v1/object/";
        Key = key;
        Bucket = bucket;
    }
}

public sealed class SupabaseStorage(HttpClient http, StorageSettings settings) : IPhotoStorage
{
    public async Task<string> SaveAsync(string name, byte[] jpeg, CancellationToken cancellation)
    {
        var path = settings.Bucket + "/" + name;
        using var request = new HttpRequestMessage(HttpMethod.Post, settings.Endpoint + path);
        request.Headers.Add("apikey", settings.Key);
        // Legacy service_role keys are JWTs. New sb_secret_ keys go only in apikey.
        if (settings.Key.StartsWith("eyJ", StringComparison.Ordinal))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.Key);
        request.Content = new ByteArrayContent(jpeg);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        try
        {
            using var response = await http.SendAsync(request, cancellation);
            response.EnsureSuccessStatusCode();
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException && !cancellation.IsCancellationRequested)
        {
            throw new Rule("Image upload failed. Please try again later.");
        }
        return settings.Endpoint + "public/" + path;
    }
}
