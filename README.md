# Sharp Soft Render

[![license MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
![C#](https://img.shields.io/badge/C%23-239120)
![.NET 11](https://img.shields.io/badge/.NET-11-512BD4?logo=dotnet&logoColor=white)
![WinForms](https://img.shields.io/badge/WinForms-512BD4)
![renderer CPU](https://img.shields.io/badge/renderer-CPU-00599C)
![Windows](https://img.shields.io/badge/Windows-0078D6)

[![GitHub Sponsors](https://img.shields.io/github/sponsors/makarov-mm?style=flat&logo=github)](https://github.com/sponsors/makarov-mm)
[![LinkedIn](https://img.shields.io/badge/LinkedIn-0A66C2?logo=linkedin&logoColor=white)](https://www.linkedin.com/in/makarov-mm/)
[![Threads](https://img.shields.io/badge/Threads-000000?logo=threads&logoColor=white)](https://www.threads.net/@m.m.makarov)
[![Instagram](https://img.shields.io/badge/Instagram-E4405F?logo=instagram&logoColor=white)](https://www.instagram.com/m.m.makarov/)

A software 3D renderer written in C#: every pixel is computed on the CPU, with no GPU API involved. WinForms and GDI+ are used only to show the finished frame and to decode textures.

![Textured torus](Screenshots/screenshot3.png)

## Features

- Perspective projection with perspective-correct interpolation of UV and normals
- Barycentric triangle rasterizer with a Z-buffer and per-pixel interpolation of depth, UV and normals; edge functions are stepped incrementally along each scanline
- Texture mapping: bilinear filtering, repeat wrapping (PNG/JPG/BMP via GDI+)
- Per-pixel lighting: Lambert diffuse + Blinn-Phong specular + ambient, smooth (Phong) shading for models with vertex normals, flat shading for CAD meshes
- Wavefront OBJ/MTL loader (v/vt/vn, negative indices, n-gon fan triangulation, map_Kd); smooth vertex normals are computed automatically when the file has none
- DXF loader: MESH (AcDbSubDMesh, faces of any size) and 3DFACE entities
- Flat drop shadow, thumbnails of every model in `Objects/`, per-monitor DPI awareness
- Math on `System.Numerics` (`Vector3`, `Matrix4x4`), no per-pixel allocations; the frame is rendered into an `int[]` colour buffer and blitted into a bitmap once
- Sample models included: textured crate cube, planet sphere and checkered torus (OBJ), four CAD parts (DXF)

## Controls

| Input | Action |
| --- | --- |
| Click a thumbnail | Show that model |
| Left mouse drag | Rotate the model |
| Mouse wheel, zoom buttons | Zoom in / out |
| `Q` / `E` | Zoom out / in while held |
| `W` / `S`, `A` / `D` | Tilt / turn the model while held |

The window title shows the frame time and the triangle count of the current model.

## Build and Run

Requires Windows and the .NET 11 SDK.

```
cd Sources
dotnet run -c Release
```

Or open `Sources/Renderer.slnx` in Visual Studio.

Models are picked up from the `Objects` folder next to the executable; drop in any `.obj` (with its `.mtl` and textures) or `.dxf` file.

## Project Layout

All sources are in `Sources/`:

| File | Role |
| --- | --- |
| `Program.cs`, `MainForm.cs` | WinForms host: thumbnails list, zoom buttons, the view, input |
| `Viewport.cs` | model + rotation + zoom, fitted to a render target and projected, with the drop shadow |
| `Rasterizer.cs` | triangle fill, Z-test, texturing and lighting |
| `RenderTarget.cs` | colour and depth buffers |
| `Mesh.cs`, `Vertex.cs` | triangle list, bounds, flat and smooth normals |
| `Texture.cs`, `TextureIO.cs` | bilinear sampling; GDI+ decoding and the bitmap blit |
| `IModelLoader.cs`, `ObjLoader.cs`, `DxfLoader.cs` | file formats |

The renderer core (`Rasterizer`, `RenderTarget`, `Mesh`, `Texture`, the loaders) does not depend on WinForms; only `MainForm` and `TextureIO` touch the UI and GDI+.

## More Screenshots

![CAD part loaded from DXF](Screenshots/screenshot1.png)

![CAD part loaded from DXF](Screenshots/screenshot2.png)

## License

[MIT](LICENSE) © 2026 Mykhailo Makarov

## Support

If you found this project interesting or useful, you can [support my work on GitHub Sponsors](https://github.com/sponsors/makarov-mm).

You can also find me on [LinkedIn](https://www.linkedin.com/in/makarov-mm/).
