using System.Drawing;
using System.Numerics;

namespace Renderer;

/// <summary>How a mesh is coloured: a flat colour, or textured and lit.</summary>
public readonly record struct Shading
{
    public Color BaseColor { get; init; }
    public Texture? Texture { get; init; }

    /// <summary>Unit direction towards the light, in screen space; null = unlit.</summary>
    public Vector3? LightDirection { get; init; }

    /// <summary>
    /// The eye of the perspective projection: the pixel it is above and its
    /// distance from the screen plane, in pixels. Decides which side of a
    /// surface is lit; null = the viewer is straight ahead of every pixel.
    /// </summary>
    public Vector3? Eye { get; init; }

    public float Ambient { get; init; }
    public float SpecularStrength { get; init; }
    public float Shininess { get; init; }

    public static Shading Unlit(Color color) => new() { BaseColor = color };

    /// <summary>Lambert diffuse + Blinn-Phong specular + ambient, Phong (per-pixel normal) shading.</summary>
    public static Shading Lit(Color baseColor, Texture? texture, Vector3 lightDirection, Vector3? eye = null,
                              float ambient = 0.15f, float specularStrength = 0.35f, float shininess = 32f) => new()
    {
        BaseColor = baseColor,
        Texture = texture,
        LightDirection = Vector3.Normalize(lightDirection),
        Eye = eye,
        Ambient = ambient,
        SpecularStrength = specularStrength,
        Shininess = shininess,
    };
}

/// <summary>
/// Barycentric triangle rasterizer with a Z-buffer. Vertices are expected in
/// screen space: X and Y in pixels, Z = 1/w, the reciprocal of the perspective
/// divisor (larger = closer to the viewer). 1/w is affine across a triangle on
/// screen, so it serves as the depth, and UV and normals are interpolated
/// perspective-correctly through it.
/// </summary>
public static class Rasterizer
{
    // The barycentric coordinates are stepped along a scanline, so rounding
    // errors add up; without some slack a pixel centre lying almost exactly on
    // an edge shared by two triangles can be rejected by both, leaving a hole.
    private const float EdgeTolerance = -1e-5f;

    /// <summary>Draws a triangle list: three consecutive vertices per triangle.</summary>
    public static void Draw(RenderTarget target, ReadOnlySpan<Vertex> triangles, in Shading shading)
    {
        for (int i = 0; i + 2 < triangles.Length; i += 3)
            DrawTriangle(target, triangles[i], triangles[i + 1], triangles[i + 2], shading);
    }

    private static void DrawTriangle(RenderTarget target, in Vertex v0, in Vertex v1, in Vertex v2, in Shading shading)
    {
        float x0 = v0.Position.X, y0 = v0.Position.Y, z0 = v0.Position.Z;
        float x1 = v1.Position.X, y1 = v1.Position.Y, z1 = v1.Position.Z;
        float x2 = v2.Position.X, y2 = v2.Position.Y, z2 = v2.Position.Z;

        float area = (x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0);
        if (MathF.Abs(area) < 1e-6f) return;   // degenerate (or edge-on)

        int minX = Math.Max(0, (int)MathF.Floor(MathF.Min(x0, MathF.Min(x1, x2))));
        int maxX = Math.Min(target.Width - 1, (int)MathF.Ceiling(MathF.Max(x0, MathF.Max(x1, x2))));
        int minY = Math.Max(0, (int)MathF.Floor(MathF.Min(y0, MathF.Min(y1, y2))));
        int maxY = Math.Min(target.Height - 1, (int)MathF.Ceiling(MathF.Max(y0, MathF.Max(y1, y2))));
        if (minX > maxX || minY > maxY) return;

        // Barycentric coordinates as signed sub-areas over the signed area:
        // inside iff none of the three is negative, whatever the winding. They are affine
        // in x, so each row starts from the exact value and steps by a constant.
        float invArea = 1f / area;
        float db0dx = -(y2 - y1) * invArea, db0dy = (x2 - x1) * invArea;
        float db1dx = -(y0 - y2) * invArea, db1dy = (x0 - x2) * invArea;
        float startX = minX + 0.5f;

        // attributes pre-multiplied by 1/w: interpolated affinely and divided
        // by the interpolated 1/w, they come out perspective-correct
        Vector2 uv0 = v0.Uv * z0, uv1 = v1.Uv * z1, uv2 = v2.Uv * z2;
        Vector3 n0 = v0.Normal * z0, n1 = v1.Normal * z1, n2 = v2.Normal * z2;

        bool lit = shading.LightDirection.HasValue;
        Vector3 light = shading.LightDirection.GetValueOrDefault();
        bool perspective = shading.Eye.HasValue;
        Vector3 eye = shading.Eye.GetValueOrDefault();
        // the highlight treats the viewer as distant (view direction +Z), so
        // the Blinn-Phong half vector is constant
        Vector3 half = lit ? Vector3.Normalize(light + Vector3.UnitZ) : Vector3.Zero;
        float specularScale = shading.SpecularStrength * 255f;
        int shininess = (int)shading.Shininess;   // integer exponents use repeated multiplication (see Pow)
        float baseR = shading.BaseColor.R, baseG = shading.BaseColor.G, baseB = shading.BaseColor.B;
        Texture? texture = shading.Texture;
        int[] pixels = target.Pixels;
        float[] depth = target.Depth;

        for (int y = minY; y <= maxY; y++)
        {
            float py = y + 0.5f;
            float b0 = ((x2 - x1) * (py - y1) - (y2 - y1) * (startX - x1)) * invArea;
            float b1 = ((x0 - x2) * (py - y2) - (y0 - y2) * (startX - x2)) * invArea;
            int row = y * target.Width;

            for (int x = minX; x <= maxX; x++, b0 += db0dx, b1 += db1dx)
            {
                float b2 = 1f - b0 - b1;
                if (b0 < EdgeTolerance || b1 < EdgeTolerance || b2 < EdgeTolerance) continue;

                float z = b0 * z0 + b1 * z1 + b2 * z2;
                int index = row + x;
                if (z <= depth[index]) continue;

                float r = baseR, g = baseG, b = baseB;
                if (texture is not null)
                {
                    Vector2 uv = (b0 * uv0 + b1 * uv1 + b2 * uv2) / z;
                    int texel = texture.Sample(uv.X, uv.Y);
                    r = (texel >> 16) & 0xFF;
                    g = (texel >> 8) & 0xFF;
                    b = texel & 0xFF;
                }

                if (lit)
                {
                    Vector3 n = VectorMath.NormalizeOrZero(b0 * n0 + b1 * n1 + b2 * n2);
                    // two-sided: face the normal towards the viewer, so models
                    // with inconsistent winding still light correctly; in
                    // perspective the viewer is in a different direction for every pixel
                    float facing = perspective ? n.X * (eye.X - x - 0.5f) + n.Y * (eye.Y - py) + n.Z * eye.Z : n.Z;
                    if (facing < 0f) n = -n;

                    float diffuse = MathF.Max(0f, Vector3.Dot(n, light));
                    float intensity = shading.Ambient + (1f - shading.Ambient) * diffuse;
                    float specular = 0f;
                    if (specularScale > 0f)
                    {
                        float highlight = Vector3.Dot(n, half);
                        if (highlight > 0f) specular = Pow(highlight, shininess, shading.Shininess) * specularScale;
                    }
                    r = r * intensity + specular;
                    g = g * intensity + specular;
                    b = b * intensity + specular;
                }

                pixels[index] = unchecked((int)0xFF000000) | (Clamp(r) << 16) | (Clamp(g) << 8) | Clamp(b);
                depth[index] = z;
            }
        }
    }

    private static int Clamp(float channel) => Math.Clamp((int)channel, 0, 255);

    // x^e for a per-pixel specular term: exponentiation by squaring when the
    // exponent is a small integer (the usual case), MathF.Pow otherwise.
    private static float Pow(float x, int integerExponent, float exponent)
    {
        if (integerExponent != exponent || integerExponent is < 1 or > 4096) return MathF.Pow(x, exponent);
        float result = 1f;
        for (int e = integerExponent; e > 0; e >>= 1, x *= x)
            if ((e & 1) != 0) result *= x;
        return result;
    }
}
