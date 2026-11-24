using UnityEngine;

/// The pictures the flat skill cards are made of, drawn in code the first
/// time they are asked for: a rounded panel, the line round it, and a
/// plain disc. All are white, to be tinted, and the two panels stretch to
/// any size without their corners being squashed.
public static class FlatCardArt
{
    private const int Size = 64;
    private const float Corner = 14f;

    private static Sprite panel, outline, disc, glow, diamond;

    /// A filled diamond with four equal sides (a square stood on its corner).
    public static Sprite Diamond
    {
        get
        {
            if (diamond != null) return diamond;
            var tex = Blank("FlatDiamond");
            float mid = (Size - 1) * 0.5f, reach = Size * 0.5f - 1f;
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    // Distance in from the slanted edge, in pixels.
                    float d = (reach - Mathf.Abs(x - mid) - Mathf.Abs(y - mid)) * 0.7071f;
                    pixels[y * Size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(d + 0.5f));
                }
            tex.SetPixels32(pixels);
            tex.Apply();
            diamond = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            diamond.name = "FlatDiamond";
            return diamond;
        }
    }

    /// A soft ball of light: bright in the middle, fading to nothing at its edge.
    public static Sprite Glow
    {
        get
        {
            if (glow != null) return glow;
            var tex = Blank("FlatGlow");
            float mid = (Size - 1) * 0.5f;
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float d = Mathf.Clamp01(Mathf.Sqrt((x - mid) * (x - mid) + (y - mid) * (y - mid)) / mid);
                    float a = (1f - d) * (1f - d);
                    pixels[y * Size + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a) * 0.5f + a * 0.5f);
                }
            tex.SetPixels32(pixels);
            tex.Apply();
            glow = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            glow.name = "FlatGlow";
            return glow;
        }
    }

    /// A filled rounded rectangle.
    public static Sprite Panel { get { if (panel == null) panel = Rounded("FlatPanel", 0f); return panel; } }

    /// Just the line round that rectangle.
    public static Sprite Outline { get { if (outline == null) outline = Rounded("FlatOutline", 2.5f); return outline; } }

    /// A filled circle.
    public static Sprite Disc
    {
        get
        {
            if (disc != null) return disc;
            var tex = Blank("FlatDisc");
            float mid = (Size - 1) * 0.5f, radius = Size * 0.5f - 1f;
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float d = Mathf.Sqrt((x - mid) * (x - mid) + (y - mid) * (y - mid));
                    pixels[y * Size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(radius - d + 0.5f));
                }
            tex.SetPixels32(pixels);
            tex.Apply();
            disc = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            disc.name = "FlatDisc";
            return disc;
        }
    }

    /// 'line' 0 = filled; otherwise only a line that thick along the edge.
    private static Sprite Rounded(string name, float line)
    {
        var tex = Blank(name);
        float half = Size * 0.5f;
        var pixels = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                // How far inside the rounded rectangle this pixel is (negative = outside).
                float px = Mathf.Abs(x + 0.5f - half) - (half - Corner), py = Mathf.Abs(y + 0.5f - half) - (half - Corner);
                float outside = new Vector2(Mathf.Max(px, 0f), Mathf.Max(py, 0f)).magnitude + Mathf.Min(Mathf.Max(px, py), 0f) - Corner;
                float inside = -outside;
                float a = Mathf.Clamp01(inside + 0.5f);
                if (line > 0f) a *= Mathf.Clamp01(line - inside + 0.5f);
                pixels[y * Size + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels32(pixels);
        tex.Apply();
        float edge = Corner + 4f;
        Sprite s = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(edge, edge, edge, edge));
        s.name = name;
        return s;
    }

    private static Texture2D Blank(string name)
    {
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        tex.name = name;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        return tex;
    }
}
