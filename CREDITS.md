# NH44 — Third-Party Toolbox Credits & Licenses

> **Selected Engine Path:** Unity `6000.7.1f1` (`URP 17.7.0`) — keeps the existing NH44 project intact and uses only the Unity-compatible subset of the 10-repo toolbox.

## Integrated Into Repository
| Project | Repository | License | Version | Status / Location |
|---|---|---|---|---|
| **FastNoise Lite** | https://github.com/Auburn/FastNoiseLite | MIT | `v1.1.1` (2024-03-05) | Installed at `NH44/Assets/ThirdParty/FastNoiseLite/FastNoiseLite.cs` |
| **Poly Haven CC0 PBR Scans** (`asphalt_02`, `concrete_pavers`, `red_brick_03`, `painted_plaster_wall`, `dark_wooden_planks`) | https://polyhaven.com/textures | CC0-1.0 (Public Domain) | 1K Diffuse/Normal/Rough | Installed at `NH44/Assets/Art/Textures/` |

## Approved External Authoring Tools / Optional Plugins (Install Locally)
| Project | Repository | License | Latest Verified Release | Role in Unity `6000.7.1f1` |
|---|---|---|---|---|
| **Effekseer** | https://github.com/effekseer/Effekseer | MIT | `1808` (2026-10-30) | Particle/VFX authoring tool + optional EffekseerForUnity plugin |
| **Material Maker** | https://github.com/RodZill4/material-maker | MIT | `1.8` (2026-10-25) | Procedural PBR texture authoring; export `_Base`, `_Normal`, `_ORM` PNGs to `NH44/Assets/Art/` |
| **meshoptimizer (`gltfpack`)** | https://github.com/zeux/meshoptimizer | MIT | `v1.3` (2026-09-25) | Optional CLI mesh optimizer for exported glTF/GLB assets before Unity import |

## Evaluated & Excluded (Do Not Force Into Unity 6)
| Project | Repository | License | Latest Verified Release | Reason Excluded |
|---|---|---|---|---|
| **Wicked Engine** | https://github.com/turanszkij/WickedEngine | MIT | `v0.72.156` (2026-12-02) | Separate standalone C++ 3D engine |
| **Jolt Physics** | https://github.com/jrouwe/JoltPhysics | MIT | `v5.7.0` (2026-11-14) | Godot 4 built-in backend; Unity uses PhysX |
| **Terrain3D** | https://github.com/TokisanGames/Terrain3D | MIT | `v1.1.0-stable` (2026-10-30) | Godot 4 GDExtension only; does not run in Unity |
| **Voxel Tools** | https://github.com/Zylann/godot_voxel | MIT | `v1.7` (2026-08-20) | Godot 4 module/extension only; does not run in Unity |
| **Recast Navigation** | https://github.com/recastnavigation/recastnavigation | Zlib | `v1.6.0` (2023-05-21) | Redundant with Unity's built-in AI Navigation |
| **ozz-animation** | https://github.com/guillaumeblanc/ozz-animation | MIT | `0.17.0` (2026-08-01) | Low-level C++ skeletal runtime; redundant with Unity Animator |
