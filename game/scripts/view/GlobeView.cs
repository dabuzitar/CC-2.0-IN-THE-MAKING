using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Meridian.App;

namespace Meridian.View;

/// <summary>The turning planet. Every country can be found by clicking on it.</summary>
public partial class GlobeView : Node3D
{
    private sealed class Place
    {
        public int Index { get; set; }
        public float Lat { get; set; }
        public float Lon { get; set; }
        public float Size { get; set; }
    }

    private readonly Dictionary<string, Place> _places = [];
    private readonly Dictionary<int, string> _byIndex = [];
    private ShaderMaterial _skin = null!,
        _air = null!;
    private Node3D _ball = null!;
    private MeshInstance3D _arc = null!;
    private ShaderMaterial _arcSkin = null!;
    private Image? _ids;
    private float _lat = 0.35f,
        _lon = -0.2f,
        _wantLat = 0.35f,
        _wantLon = -0.2f,
        _dist = 3.1f,
        _wantDist = 3.1f;
    private double _still;
    public Camera3D Camera { get; private set; } = null!;

    /// <summary>Turns by itself when nobody touches it.</summary>
    public bool Idle = true;

    /// <summary>Moves the planet away from the middle of the screen, in parts of the screen width.</summary>
    public Vector2 Shift;

    public override void _Ready()
    {
        string? list = Content.Find("globe/places.json");
        if (list != null)
            foreach (
                var (id, p) in JsonSerializer.Deserialize<Dictionary<string, Place>>(
                    File.ReadAllText(list),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
                ) ?? []
            )
            {
                _places[id] = p;
                _byIndex[p.Index] = id;
            }
        _ids = Content.LoadImage("globe/ids");
        AddChild(_ball = new Node3D());
        _skin = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/globe.gdshader") };
        if (Content.Texture("globe/map") is { } map)
            _skin.SetShaderParameter("map", map);
        if (Content.Texture("globe/lights") is { } lights)
            _skin.SetShaderParameter("lights", lights);
        if (_ids != null)
        {
            _skin.SetShaderParameter("ids", ImageTexture.CreateFromImage(_ids));
            _skin.SetShaderParameter("size", new Vector2(_ids.GetWidth(), _ids.GetHeight()));
        }
        if (Content.Texture("textures/noise") is { } noise)
            _skin.SetShaderParameter("detail", noise);
        _ball.AddChild(
            new MeshInstance3D
            {
                Mesh = new SphereMesh
                {
                    Radius = 1,
                    Height = 2,
                    RadialSegments = 128,
                    Rings = 64,
                },
                MaterialOverride = _skin,
            }
        );
        _air = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/air.gdshader") };
        AddChild(
            new MeshInstance3D
            {
                Mesh = new SphereMesh
                {
                    Radius = 1.17f,
                    Height = 2.34f,
                    RadialSegments = 96,
                    Rings = 48,
                },
                MaterialOverride = _air,
            }
        );
        _arcSkin = new ShaderMaterial
        {
            Shader = new Shader
            {
                Code =
                    "shader_type spatial;\nrender_mode unshaded, blend_add, cull_disabled, depth_draw_never;\nuniform vec3 from_color : source_color; uniform vec3 to_color : source_color;\nvoid fragment() { float t = fract(UV.x * 1.0 - TIME * 0.45); ALBEDO = mix(from_color, to_color, UV.x) * (0.28 + 2.6 * pow(t, 9.0)); ALPHA = smoothstep(0.0, 0.05, UV.x) * smoothstep(1.0, 0.95, UV.x); }",
            },
        };
        _ball.AddChild(_arc = new MeshInstance3D { MaterialOverride = _arcSkin, Visible = false });
        AddChild(
            Camera = new Camera3D
            {
                Fov = 38,
                Near = 0.05f,
                Far = 60,
                Current = true,
            }
        );
        AddChild(new WorldEnvironment { Environment = Space() });
        Aim();
    }

    private static Godot.Environment Space()
    {
        var sky = new Sky
        {
            SkyMaterial = new ShaderMaterial
            {
                Shader = new Shader
                {
                    Code = """
                        shader_type sky;
                        float h(vec3 p) { p = fract(p * vec3(443.897, 441.423, 437.195)); p += dot(p, p.yxz + 19.19); return fract((p.x + p.y) * p.z); }
                        void sky() {
                            vec3 d = EYEDIR * 210.0, c = floor(d), f = fract(d) - 0.5;
                            float s = h(c);
                            float star = step(0.9972, s) * smoothstep(0.42, 0.0, length(f)) * (0.35 + 1.5 * fract(s * 917.0));
                            float band = pow(max(0.0, 1.0 - abs(dot(EYEDIR, normalize(vec3(0.35, 0.8, 0.3))))), 5.0);
                            COLOR = vec3(0.004, 0.007, 0.014) + vec3(0.012, 0.016, 0.03) * band + star * mix(vec3(1.0, 0.85, 0.7), vec3(0.7, 0.85, 1.0), fract(s * 331.0));
                        }
                        """,
                },
            },
            RadianceSize = Sky.RadianceSizeEnum.Size32,
        };
        return new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Disabled,
            GlowEnabled = true,
            GlowIntensity = 0.5f,
            GlowHdrThreshold = 0.95f,
            TonemapMode = Godot.Environment.ToneMapper.Linear,
        };
    }

    /// <summary>0 = clear view of the map, 1 = thick clouds.</summary>
    public float Clouds
    {
        set => _skin.SetShaderParameter("clouds", value);
    }

    private static Vector3 Point(float lat, float lon) => new(MathF.Cos(lat) * MathF.Sin(lon), MathF.Sin(lat), MathF.Cos(lat) * MathF.Cos(lon));

    public void Mark(string me, string foe, string place)
    {
        _skin.SetShaderParameter("me", IndexOf(me));
        _skin.SetShaderParameter("foe", IndexOf(foe));
        _skin.SetShaderParameter("place", IndexOf(place));
        _arc.Visible = false;
        if (!_places.TryGetValue(me, out var a) || !_places.TryGetValue(foe, out var b) || me == foe)
            return;
        _arc.Mesh = Arc(Point(Mathf.DegToRad(a.Lat), Mathf.DegToRad(a.Lon)), Point(Mathf.DegToRad(b.Lat), Mathf.DegToRad(b.Lon)));
        _arcSkin.SetShaderParameter("from_color", new Color(0.25f, 0.6f, 1));
        _arcSkin.SetShaderParameter("to_color", new Color(1, 0.3f, 0.2f));
        _arc.Visible = true;
    }

    public void Colors(Color me, Color foe)
    {
        _skin.SetShaderParameter("me_color", me);
        _skin.SetShaderParameter("foe_color", foe);
    }

    public void Hover(string? id) => _skin.SetShaderParameter("hover", id == null ? 0 : IndexOf(id));

    private int IndexOf(string id) => _places.TryGetValue(id, out var p) ? p.Index : 0;

    /// <summary>Flat ribbon that rises over the planet, as a missile would fly.</summary>
    private static ArrayMesh Arc(Vector3 a, Vector3 b)
    {
        const int n = 64;
        float angle = a.AngleTo(b),
            rise = 0.05f + 0.16f * angle / Mathf.Pi;
        Vector3 axis = a.Cross(b).Normalized();
        if (axis == Vector3.Zero)
            axis = Vector3.Up;
        var v = new Vector3[(n + 1) * 2];
        var uv = new Vector2[v.Length];
        var idx = new List<int>();
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            Vector3 p = a.Rotated(axis, angle * t) * (1.004f + rise * 4 * t * (1 - t));
            v[i * 2] = p + axis * 0.0045f;
            v[i * 2 + 1] = p - axis * 0.0045f;
            uv[i * 2] = new Vector2(t, 0);
            uv[i * 2 + 1] = new Vector2(t, 1);
            if (i < n)
                idx.AddRange([i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 1, i * 2 + 3, i * 2 + 2]);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v;
        arrays[(int)Mesh.ArrayType.TexUV] = uv;
        arrays[(int)Mesh.ArrayType.Index] = idx.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>Turns the planet to a country, or to the middle between two.</summary>
    public void Show(params string[] ids)
    {
        var points = ids.Where(_places.ContainsKey).Select(i => Point(Mathf.DegToRad(_places[i].Lat), Mathf.DegToRad(_places[i].Lon))).ToList();
        if (points.Count == 0)
            return;
        var mid = points.Aggregate(Vector3.Zero, (s, p) => s + p);
        if (mid.Length() < 0.2f)
            mid = points[0];
        mid = mid.Normalized();
        _wantLat = Math.Clamp(MathF.Asin(mid.Y), -0.8f, 0.8f); // not straight onto a pole
        _wantLon = MathF.Atan2(mid.X, mid.Z);
        if (points.Count == 1)
            _wantDist = Math.Clamp(1.65f + _places[ids.First(_places.ContainsKey)].Size * 0.030f, 1.75f, 2.7f);
        else
            _wantDist = Math.Clamp(2.0f + points[0].AngleTo(points[^1]) * 0.55f, 2.2f, 3.1f);
        while (_wantLon - _lon > Mathf.Pi)
            _wantLon -= Mathf.Tau;
        while (_wantLon - _lon < -Mathf.Pi)
            _wantLon += Mathf.Tau;
        _still = 6;
    }

    public void Drag(Vector2 pixels)
    {
        float k = 0.0022f * (_dist - 0.75f);
        _wantLon -= pixels.X * k;
        _wantLat = Math.Clamp(_wantLat + pixels.Y * k, -1.35f, 1.35f);
        _lon = _wantLon;
        _lat = _wantLat;
        _still = 12;
    }

    public void Zoom(float steps)
    {
        _wantDist = Math.Clamp(_wantDist * MathF.Pow(0.88f, steps), 1.35f, 3.6f);
        _still = 12;
    }

    public void Far(float distance) => _wantDist = distance;

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, 0.1),
            k = 1 - MathF.Exp(-dt * 5);
        _still -= dt;
        if (Idle && _still <= 0)
            _wantLon += dt * 0.045f;
        _lon += (_wantLon - _lon) * k;
        _lat += (_wantLat - _lat) * k;
        _dist += (_wantDist - _dist) * k;
        Aim();
    }

    private void Aim()
    {
        Vector3 at = Point(_lat, _lon);
        Camera.Position = at * _dist;
        Camera.LookAt(Vector3.Zero, Vector3.Up);
        float size = 2 * _dist * MathF.Tan(Mathf.DegToRad(Camera.Fov) / 2);
        Camera.HOffset = -Shift.X * size;
        Camera.VOffset = Shift.Y * size;
        // the sun follows a little, so the visible side is mostly day
        Vector3 sun = (at + Camera.Transform.Basis.X * 0.75f + Vector3.Up * 0.35f).Normalized();
        _skin.SetShaderParameter("sun", sun);
        _air.SetShaderParameter("sun", sun);
    }

    public string? CountryAt(Vector2 mouse)
    {
        if (_ids == null)
            return null;
        Vector3 o = Camera.ProjectRayOrigin(mouse),
            d = Camera.ProjectRayNormal(mouse);
        float b = o.Dot(d),
            c = o.LengthSquared() - 1,
            q = b * b - c;
        if (q < 0)
            return null;
        Vector3 p = o + d * (-b - MathF.Sqrt(q));
        float u = MathF.Atan2(p.X, p.Z) / Mathf.Tau + 0.5f,
            v = MathF.Acos(Math.Clamp(p.Y, -1, 1)) / Mathf.Pi;
        int x = Math.Clamp((int)(u * _ids.GetWidth()), 0, _ids.GetWidth() - 1),
            y = Math.Clamp((int)(v * _ids.GetHeight()), 0, _ids.GetHeight() - 1);
        // small islands get a little help
        for (int r = 0; r <= 5; r++)
            foreach (var (dx, dy) in new[] { (0, 0), (r, 0), (-r, 0), (0, r), (0, -r), (r, r), (-r, -r), (r, -r), (-r, r) })
            {
                var col = _ids.GetPixel(Mathf.PosMod(x + dx, _ids.GetWidth()), Math.Clamp(y + dy, 0, _ids.GetHeight() - 1));
                int id = col.R8 + 256 * col.G8;
                if (id > 0 && _byIndex.TryGetValue(id, out var name))
                    return name;
            }
        return null;
    }

    /// <summary>Place of a country on the screen, or null when it is behind the planet.</summary>
    public Vector2? OnScreen(string id)
    {
        if (!_places.TryGetValue(id, out var p))
            return null;
        Vector3 at = Point(Mathf.DegToRad(p.Lat), Mathf.DegToRad(p.Lon));
        if (at.Dot((Camera.GlobalPosition - at).Normalized()) < 0.08f)
            return null;
        return Camera.UnprojectPosition(at * 1.01f);
    }
}
