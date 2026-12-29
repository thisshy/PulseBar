using System.Diagnostics;
using System.Text.Json;

namespace LiteMonitor.src.Core;

/// <summary>One JSON snapshot and its last valid predecessor. The caller holds the file's I/O lock.</summary>
internal sealed class SnapshotFile(string name)
{
    internal string Path { get; } = System.IO.Path.Combine(AppContext.BaseDirectory, name);
    private string Backup => Path + ".bak";
    private string Temp => Path + ".tmp";
    private (long Length, long Written)? _verified;

    private (long, long)? Stamp()
    {
        var f = new FileInfo(Path);
        return f.Exists ? (f.Length, f.LastWriteTimeUtc.Ticks) : null;
    }

    internal T? Load<T>(Func<string, T?> read, Func<T, bool>? intact = null) where T : class
    {
        // Record the generation we actually opened, before another process can replace it.
        var stamp = Stamp();
        var primary = read(Path);
        if (primary != null && (intact == null || intact(primary)))
        {
            _verified = stamp;
            return primary;
        }

        // Never rotate damaged data over a good backup. If both copies have damaged
        // rows, let the caller salvage the remaining rows rather than losing them all.
        _verified = null;
        var backup = read(Backup);
        if (backup != null && (intact == null || intact(backup))) return backup;
        return primary ?? backup;
    }

    internal void Save<T>(T snapshot, JsonSerializerOptions? options = null)
    {
        string temp = Temp;
        try
        {
            using (var output = File.Create(temp))
                JsonSerializer.Serialize(output, snapshot, options);

            if (_verified.HasValue && Stamp() == _verified)
                ReplaceVerified(temp);
            else
                File.Move(temp, Path, overwrite: true);

            _verified = Stamp();
        }
        catch
        {
            try { File.Delete(temp); }
            catch (Exception e) { Debug.WriteLine(e.Message); }
            throw;
        }
    }

    private void ReplaceVerified(string temp)
    {
        try
        {
            File.Replace(temp, Path, Backup);
        }
        catch (Exception e) when (e is PlatformNotSupportedException or IOException)
        {
            // Volumes without ReplaceFile support still keep an intact previous generation.
            if (!File.Exists(temp) || Stamp() != _verified) throw;
            string staging = Backup + ".tmp";
            try
            {
                File.Copy(Path, staging, overwrite: true);
                File.Move(staging, Backup, overwrite: true);
                File.Move(temp, Path, overwrite: true);
            }
            finally
            {
                try { File.Delete(staging); }
                catch (Exception error) { Debug.WriteLine(error.Message); }
            }
        }
    }

    internal void Delete()
    {
        _verified = null;
        File.Delete(Path);
        File.Delete(Backup);
        File.Delete(Temp);
    }
}
