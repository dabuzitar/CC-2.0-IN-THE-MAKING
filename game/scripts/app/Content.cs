using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Meridian.Sim;

namespace Meridian.App;

/// <summary>
/// Finds and loads everything that is not code: data, models, textures, icons, flags and sounds.
/// They are ordinary files next to the game. A file with the same path inside the folder "custom"
/// is used instead of the original, so anything can be swapped without touching the original files.
/// </summary>
public static class Content
{
    private static readonly List<string> Roots = [];
    private static readonly Dictionary<string, ImageTexture?> Textures = [];
    private static readonly Dictionary<string, AudioStream?> Sounds = [];

    static Content()
    {
        string beside = OS.GetExecutablePath().GetBaseDir();
        string home = Directory.Exists(Path.Combine(beside, "data")) ? beside : ProjectSettings.GlobalizePath("res://");
        Roots.Add(Path.Combine(home, "custom"));
        Roots.Add(home);
    }

    public static string Home => Roots[^1];

    /// <summary>Full path of a file such as "models/apc.glb", or null when it does not exist.</summary>
    public static string? Find(string relative) => Roots.Select(r => Path.Combine(r, relative)).FirstOrDefault(File.Exists);

    public static string? FindAny(string relative, params string[] endings) => endings.Select(e => Find(relative + e)).FirstOrDefault(p => p != null);

    public static GameData LoadData() =>
        GameData.Load(Path.Combine(Home, "data"), Directory.Exists(Path.Combine(Roots[0], "data")) ? Path.Combine(Roots[0], "data") : "");

    /// <summary>All entries of the list files in one data folder, for example "effects". The player's own files in "custom" come last, so they win.</summary>
    public static IEnumerable<T> Entries<T>(string folder)
    {
        foreach (string root in new[] { Path.Combine(Home, "data", folder), Path.Combine(Home, "custom", "data", folder) })
        {
            if (!Directory.Exists(root))
                continue;
            foreach (string file in Directory.GetFiles(root, "*.json").Order())
            {
                T[] list = [];
                try
                {
                    list = JsonSerializer.Deserialize<T[]>(File.ReadAllText(file), GameData.Json) ?? [];
                }
                catch (Exception e) when (e is JsonException or IOException)
                {
                    GD.PushError($"{file}: {e.Message}");
                }
                foreach (var entry in list)
                    yield return entry;
            }
        }
    }

    public static Image? LoadImage(string relative)
    {
        string? path = FindAny(relative, ".png", ".webp", ".jpg");
        if (path == null)
            return null;
        var img = Image.LoadFromFile(path);
        return img.IsEmpty() ? null : img;
    }

    /// <summary>Several pictures of 512 x 512 dots that a shader uses as one texture with layers.</summary>
    public static Texture2DArray Layers(string folder, string[] names, string ending)
    {
        var images = new Godot.Collections.Array<Image>();
        foreach (string n in names)
        {
            var img = LoadImage(folder + n + ending) ?? Image.CreateEmpty(512, 512, false, Image.Format.Rgba8);
            img.Convert(Image.Format.Rgba8);
            if (img.GetWidth() != 512 || img.GetHeight() != 512)
                img.Resize(512, 512, Image.Interpolation.Lanczos);
            img.GenerateMipmaps();
            images.Add(img);
        }
        var array = new Texture2DArray();
        array.CreateFromImages(images);
        return array;
    }

    /// <summary>Loads a texture once and keeps it. The name has no file ending.</summary>
    public static ImageTexture? Texture(string relative, bool mipmaps = true)
    {
        if (Textures.TryGetValue(relative, out var known))
            return known;
        var img = LoadImage(relative);
        if (img != null && mipmaps)
            img.GenerateMipmaps();
        return Textures[relative] = img == null ? null : ImageTexture.CreateFromImage(img);
    }

    /// <summary>A photograph of the interface. Weak computers get it at half the size.</summary>
    public static ImageTexture? Photo(string name)
    {
        string relative = "photos/" + name;
        if (Textures.TryGetValue(relative, out var known))
            return known;
        var img = LoadImage(relative);
        if (img != null)
        {
            if (Settings.Now.Quality.Light)
                img.Resize(img.GetWidth() / 2, img.GetHeight() / 2, Image.Interpolation.Lanczos);
            img.GenerateMipmaps();
        }
        return Textures[relative] = img == null ? null : ImageTexture.CreateFromImage(img);
    }

    public static AudioStream? Sound(string name)
    {
        if (Sounds.TryGetValue(name, out var known))
            return known;
        string? path = FindAny("sounds/" + name, ".ogg", ".wav", ".mp3");
        AudioStream? stream = path switch
        {
            null => null,
            _ when path.EndsWith(".ogg") => AudioStreamOggVorbis.LoadFromFile(path),
            _ when path.EndsWith(".mp3") => AudioStreamMP3.LoadFromFile(path),
            _ => AudioStreamWav.LoadFromFile(path),
        };
        // files whose name begins with "loop_" are made without a seam and never end
        if (name.StartsWith("loop_"))
            switch (stream)
            {
                case AudioStreamWav w:
                    w.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                    w.LoopEnd = (int)Math.Round(w.GetLength() * w.MixRate);
                    break;
                case AudioStreamOggVorbis o:
                    o.Loop = true;
                    break;
                case AudioStreamMP3 m:
                    m.Loop = true;
                    break;
            }
        return Sounds[name] = stream;
    }
}
