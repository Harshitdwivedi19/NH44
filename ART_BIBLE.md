# NH44 — Art Bible

## 1. Visual Identity
Grounded, sunlit South Asian contemporary realism contrasted with stark geometric obsidian-and-violet supernatural anomalies. Avoid oversaturated toy-block palettes.

## 2. Established Prototype Palette (`Palette.cs`)
- **Surfaces:** Tarmac `#1F242B`, Asphalt Shoulder `#4B4740`, Concrete `#8E8C84`, Concrete Light `#B8B2A6`
- **Architecture:** Sandstone `#B88462`, Limestone `#C8BEB0`, Sage Plaster `#6E7F70`, Brick Terracotta `#9E543D`, IT Glass Blue `#34506E`
- **Flora & Fields:** Field Mustard `#7A7F3C`, Foliage Neem `#3E5B32`, Foliage Eucalyptus `#4C6B46`, Bark `#4C3A2C`, Foothill Slate `#5D6E68`
- **Atmosphere:** Sun Warm `#FFE6BE`, Sky Cool `#7DAAD6`, Dawn Warm `#F09C5C`, Night Sky `#10192E`, Horizon Haze `#B8C8D8`
- **Supernatural:** Anomaly Violet `#7C3AED`, Anomaly Glow `#A855F7`
- **Signage:** Highway Green `#1B5A3E` (fictional Meridian Corridor Authority markings only)

## 3. PBR Material & Asset Standards (Target for Blender Pipeline)
- Real-world metric scale (`1 unit = 1m`), Y-up in Unity (`-Z` forward or consistent FBX export preset), clean pivots at ground contact.
- PBR maps: Base Color (sRGB, no baked directional light), Metallic/Smoothness (linear packed), Normal (tangent-space OpenGL/DirectX conversion verified on import), AO (linear).
- **Quality Classification:** `Blockout` → `Prototype` → `Gameplay-ready` → `Art-review candidate` → `Production-approved`. All current `SampleScene` geometry is `Prototype` (primitives + procedural C# textures).
