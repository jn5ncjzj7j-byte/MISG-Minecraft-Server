using System.Net;
using System.Net.Http.Headers;

namespace MISG.Host;

public static class ResumableHttpDownloader
{
    public static async Task<string> DownloadAsync(
        HttpClient client,
        string url,
        string destination,
        Action<string>? progress = null,
        CancellationToken cancellationToken = default,
        Action<int>? percentProgress = null)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidDataException("The download URL must use HTTPS.");

        var fullDestination = Path.GetFullPath(destination);
        var directory = Path.GetDirectoryName(fullDestination)
            ?? throw new InvalidOperationException("The download destination folder could not be determined.");
        Directory.CreateDirectory(directory);

        var partial = fullDestination + ".partial";
        var marker = partial + ".url";
        if (File.Exists(marker))
        {
            var savedUrl = await File.ReadAllTextAsync(marker, cancellationToken);
            if (!savedUrl.Equals(url, StringComparison.Ordinal))
            {
                DeleteIfExists(partial);
                DeleteIfExists(marker);
            }
        }
        else if (File.Exists(partial))
        {
            DeleteIfExists(partial);
        }

        await File.WriteAllTextAsync(marker, url, cancellationToken);
        Exception? lastFailure = null;

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var offset = File.Exists(partial) ? new FileInfo(partial).Length : 0;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                if (offset > 0)
                    request.Headers.Range = new RangeHeaderValue(offset, null);

                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && offset > 0)
                {
                    DeleteIfExists(partial);
                    if (attempt < 3)
                        continue;
                    response.EnsureSuccessStatusCode();
                }

                response.EnsureSuccessStatusCode();
                var append = offset > 0 && response.StatusCode == HttpStatusCode.PartialContent;
                if (append)
                {
                    if (response.Content.Headers.ContentRange?.From != offset)
                        throw new InvalidDataException("The download server returned an invalid byte range.");
                }
                else
                {
                    offset = 0;
                }

                var expectedLength = response.Content.Headers.ContentRange?.Length;
                if (expectedLength is null && response.Content.Headers.ContentLength is long contentLength)
                    expectedLength = offset + contentLength;

                progress?.Invoke(append
                    ? $"Resuming download at {offset:N0} bytes..."
                    : attempt == 1 ? "Downloading file..." : $"Restarting download (attempt {attempt} of 3)...");

                await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken))
                await using (var output = new FileStream(
                    partial,
                    append ? FileMode.Append : FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    81920,
                    FileOptions.Asynchronous | FileOptions.SequentialScan))
                {
                    var buffer = new byte[81920];
                    long transferred = offset;
                    int read;
                    while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
                    {
                        await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                        transferred += read;
                        if (expectedLength is long totalLength && totalLength > 0)
                            percentProgress?.Invoke((int)Math.Clamp(transferred * 100 / totalLength, 0, 100));
                    }
                    await output.FlushAsync(cancellationToken);
                }

                var actualLength = new FileInfo(partial).Length;
                if (expectedLength is long expected && actualLength != expected)
                    throw new IOException($"The download is incomplete ({actualLength:N0} of {expected:N0} bytes).");

                File.Move(partial, fullDestination, true);
                DeleteIfExists(marker);
                percentProgress?.Invoke(100);
                progress?.Invoke("Download completed.");
                return fullDestination;
            }
            catch (Exception ex) when (ex is not OperationCanceledException && attempt < 3)
            {
                lastFailure = ex;
                var delay = TimeSpan.FromSeconds(Math.Pow(2, attempt));
                progress?.Invoke($"Download attempt {attempt} failed: {ex.Message}. Retrying in {delay.TotalSeconds:N0}s...");
                await Task.Delay(delay, cancellationToken);
            }
        }

        throw lastFailure ?? new IOException("The download failed after multiple attempts. Any partial data has been kept for resuming.");
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path))
            File.Delete(path);
    }
}
