using System.IO;
using System.Text.Json;

namespace IPhoneView.Touch;

// A point in the video picture (0..1), bound to a key. Portrait and landscape
// keep separate sets because the same spot means a different button.
internal sealed record KeyBinding(string Key, bool Landscape, double U, double V);

internal sealed class KeyBindings
{
    private readonly string _path;
    private readonly List<KeyBinding> _items = [];

    public KeyBindings(string path)
    {
        _path = path;
        try
        {
            if (File.Exists(path))
                _items.AddRange((JsonSerializer.Deserialize<List<KeyBinding>>(File.ReadAllText(path)) ?? [])
                    .Where(item => item is { Key: not null } && item.U is >= 0 and <= 1 && item.V is >= 0 and <= 1));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException) { }
    }

    public KeyBinding? Find(string key, bool landscape) =>
        _items.Find(item => item.Key == key && item.Landscape == landscape);

    public string[] Keys(bool landscape) =>
        _items.Where(item => item.Landscape == landscape).Select(item => item.Key).ToArray();

    public bool Set(KeyBinding binding)
    {
        _items.RemoveAll(item => item.Key == binding.Key && item.Landscape == binding.Landscape);
        _items.Add(binding);
        return Save();
    }

    public bool Clear(bool landscape)
    {
        _items.RemoveAll(item => item.Landscape == landscape);
        return Save();
    }

    private bool Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(_items));
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return false; }
    }
}
