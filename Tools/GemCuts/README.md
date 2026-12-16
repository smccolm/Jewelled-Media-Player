# Emerald button cuts

The two buttons use orthographic renders of closed convex solids. All coordinates are in girdle radii. The girdle is the narrow band at the outer edge. The crown faces the viewer and the pavilion returns light from below.

## Geometry

- **Play and Pause** share the Starburst #58 cut. Rotating the middle of three regular 16-sided rings by 11.25° gives two bands of 32 alternating triangles. Sixteen more triangles rise to the center. Below the girdle, a 16-sided ring and an eight-sided ring form a pavilion with 64 faces. The tracer also cuts narrow bevels along crown edges to catch the studio lights.
- **Stop** has a square table and an eight-sided shoulder above a 16-sided girdle. Below that, a second eight-sided tier narrows to a point. The whole cut repeats every 90°.

The rows of triangles take inspiration from [Portuguese cuts](https://www.gemselect.com/help/faq/portuguese-cut.php). Play uses its own geometry with an entirely triangular crown.

[Cut.cs](./Cut.cs) finds the supporting planes through each set of points. It merges coplanar triangles into one polished polygon, checks winding, matches each directed edge to its opposite, and verifies volume, convexity, Euler characteristic and rotational symmetry. The exported OBJ files preserve the original polygon faces before polishing.

## Rendering

[Optics.cs](./Optics.cs) traces rays through the solid in linear light. At each boundary it applies Snell refraction and unpolarized Fresnel reflection. When no ray can leave the stone, all remaining energy reflects internally. Travel through the material attenuates each color channel exponentially. The model assumes a uniform refractive index of 1.58 and artistic absorption coefficients. It omits dispersion, inclusions and light bounced off the metal rim. Paths end after 16 internal reflections or when the strongest channel falls below 0.0001.

Soft studio lights surround both stones. Two extra rings of light on Play separate the alternating slopes of the triangular facets. A global exposure per channel and a shared contrast exponent per stone target the mean sRGB and linear luminance of the original Play cut sample. The sample excludes the center symbol and bezel.

The renderer samples a moving strip light along the same ray paths. The player blends between 16 precomputed light maps during hover and press. The sharp star sparkles remain independent. No ray tracing runs in the audio player.

## Reproduction

Run these commands from the repository root on Windows with the .NET 10 SDK. The first render writes the two stones, light maps, OBJ models and a diagram to `artifacts/preview/gems`.

```powershell
. .\Env.ps1
dotnet run --project Tools/GemCuts -c Release
```

To update the four embedded PNGs in `Player/Stones`, run the following and rebuild the player.

```powershell
dotnet run --project Tools/GemCuts -c Release -- --bake
.\Build.ps1 -Offline
.\Test.ps1 -Suite Fast
```

Normal player builds use the checked-in PNG files.
