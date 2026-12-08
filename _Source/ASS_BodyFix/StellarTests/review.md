# Independent stellar radiation validation — 2026-12-06

Result: host checks passed. No source changes required by this review.

- Final plugin binary SHA-256: `20b77d34384558d6b439060db6b08b962a6145a526f0fd3cfb595e5438d9b2ae`.
- Distance source SHA-256: `524fbd50ecb7dc5b8655222f69fbd9d08028e02d3ea4bc24cbac020b03afd19b`.
- Luminosity source SHA-256: `9631a2820087920e8bfcd672edda06947584d63ed70e40823b984e06a9051d16`.
- Real installed IL: 5 targets; each has exactly 2 production centre-distance helper calls, unchanged original branches and occlusion/atmosphere calls, verified stack flow and successful DynamicMethod emission.
- Real-body mutation rejection: 10 cases total (duplicate radius access and changed 4π normalization on each target).
- Distance helper: 8 invalid/edge inputs and 5 physical irradiance invariants.
- Luminosity/config/lifecycle: 18 groups, 71 assertions passed using the actual production source with host stand-ins.
- The first hand-entered Mercury expected value differed by 0.004 W/m²; checked against the independently audited luminosity and perihelion radius, corrected the **test expectation**, and reran. No product defect was involved.

## Remaining runtime validation

Host checks cannot run Unity native camera/physics calls or the game's Mono Harmony detours. Forced JIT preparation reaches Unity ECall restrictions; no live-game success is claimed. Restart KSP, use a fresh or pre-overheating vessel, inspect corrected solar flux outside/near the photosphere, test an eclipse and default solar-panel path. Stellar interior flux is capped at the photospheric boundary as a numerical model boundary, not a simulation of core plasma.
