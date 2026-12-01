using System.Drawing;
using System.Numerics;

namespace Renderer;

/// <summary>
/// A model, its orientation and zoom, and how they are drawn into a
/// <see cref="RenderTarget"/>: the model fitted to the target, in perspective,
/// lit, with a flat drop shadow behind it. Used for the main view and the thumbnails.
/// </summary>
public sealed class Viewport
{
    public const int MinZoom = 2, MaxZoom = 20, DefaultZoom = 10;   // tenths

    // Distance from the eye to the model's centre, in radii of the model's
    // bounding sphere: the smaller, the stronger the perspective.
    private const float EyeDistanceInRadii = 4f;

    // Depth (1/w) of the shadow: behind anything the projection can produce.
    private const float ShadowDepth = 0f;

    /// <summary>
    /// Directional light in screen space: from the upper left towards the
    /// viewer (+Z is closer to the camera in this pipeline).
    /// </summary>
    public static readonly Vector3 LightDirection = Vector3.Normalize(new Vector3(-0.35f, -0.5f, 0.85f));

    private static readonly Color Background = Color.Azure;
    private static readonly Color ModelColor = Color.GhostWhite;
    private static readonly Color ShadowColor = Color.Gray;

    private Vertex[] _scratch = [];

    public Mesh? Model { get; set; }

    /// <summary>Model orientation; starts tilted so the three axes are all visible.</summary>
    public Matrix4x4 Rotation { get; set; } = InitialRotation;

    /// <summary>Scale in tenths: 10 fits the model to the target.</summary>
    public int Zoom { get; set; } = DefaultZoom;

    public bool DrawShadow { get; set; } = true;

    // turned first, then tilted towards the viewer, so vertical edges stay upright on screen
    public static Matrix4x4 InitialRotation => RotationY(30f) * RotationX(30f);

    // Screen space is Y-down, so to a viewer the right-handed rotations of
    // System.Numerics run the other way round; these helpers take the angle
    // in degrees as seen on screen.
    public static Matrix4x4 RotationX(float degrees) => Matrix4x4.CreateRotationX(-float.DegreesToRadians(degrees));
    public static Matrix4x4 RotationY(float degrees) => Matrix4x4.CreateRotationY(-float.DegreesToRadians(degrees));

    public void Render(RenderTarget target)
    {
        target.Clear(Background);
        if (Model is not { VertexCount: > 0 } model) return;

        Vector3 size = model.Size;
        float extent = MathF.Max(size.X, MathF.Max(size.Y, size.Z));
        if (extent <= 0f) return;
        float scale = Math.Min(target.Width, target.Height) / 2f / extent * (Zoom / 10f);
        var centre = new Vector2(target.Width / 2f, target.Height / 2f);

        // The eye looks at the model's centre from the +Z side. Its distance
        // follows the size of the model on screen, so zooming scales the
        // picture without changing the perspective, and the model (which never
        // reaches further than one radius) always stays in front of the eye.
        float eyeDistance = scale * size.Length() / 2f * EyeDistanceInRadii;

        if (_scratch.Length < model.VertexCount) _scratch = new Vertex[model.VertexCount];
        Span<Vertex> vertices = _scratch.AsSpan(0, model.VertexCount);

        model.Transform(Matrix4x4.CreateScale(scale) * Rotation, vertices);
        Project(vertices, centre, eyeDistance);
        Rasterizer.Draw(target, vertices, Shading.Lit(ModelColor, model.Texture, LightDirection, new Vector3(centre, eyeDistance)));

        if (DrawShadow)
        {
            // the silhouette of the model, offset down-left as if lit from the
            // upper right and pushed behind everything; drawn after the model,
            // so the Z-test keeps it out of the model's pixels
            float offset = 100f * (Zoom / 10f);
            foreach (ref Vertex vertex in vertices)
                vertex.Position = new Vector3(vertex.Position.X - offset, vertex.Position.Y + offset, ShadowDepth);
            Rasterizer.Draw(target, vertices, Shading.Unlit(ShadowColor));
        }
    }

    // Perspective projection of view-space vertices (origin at the model's
    // centre, +Z towards the viewer) into the screen space the rasterizer expects.
    private static void Project(Span<Vertex> vertices, Vector2 centre, float eyeDistance)
    {
        foreach (ref Vertex vertex in vertices)
        {
            Vector3 position = vertex.Position;
            float inverseW = eyeDistance / (eyeDistance - position.Z);
            vertex.Position = new Vector3(centre.X + position.X * inverseW, centre.Y + position.Y * inverseW, inverseW);
        }
    }
}
