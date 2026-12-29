# HAPSync - Revit to Carrier HAP Bidirectional Integration

A Revit 2025 add-in (.NET 8.0 / WPF) that validates MEP models, applies ASHRAE defaults and mechanical auto-fixes through a unified Diff/Review UI, exports optimized gbXML for Carrier HAP, and imports calculated HAP loads back into Revit with proper unit conversion.

## Features

### 1. Pre-Processor (Model Validation)
Validates your Revit model before export:

| Validator | Checks |
|-----------|--------|
| **Location & Weather** | Site latitude/longitude, default Boston/(0,0) coordinates, True North angle, Energy Settings Ground Plane |
| **Space Validator** | Unbounded spaces, zero-volume spaces, unplaced spaces, level-grouped overlapping spaces, configurable critical parameters |
| **Zone Validator** | Unzoned spaces (including Revit's `Default` zone), empty zones, duplicate/unnamed zones |
| **Plenum Validator** | Parameter vs. name plenum mismatch, plenum zone separation, reasonable heights |
| **Building Envelope** | Wall/roof/floor thermal properties, window glazing U-value/SHGC checks, room-bounding wall coverage |
| **Construction** | Envelope-used material thermal conductivity, space conditioning types, Energy Analysis settings |

### 2. Mechanical Auto-Fixes & ASHRAE Defaults
- **Auto-Fixes (`AutoFixesCommand`)**: Syncs MEP space names/numbers from local or linked architectural rooms and enables Room Bounding on selected or model walls — all previewed via `ReviewActionsDialog`.
- **ASHRAE Defaults (`ApplyASHRAEDefaultsCommand`)**: Applies ASHRAE 90.1-2019 / 62.1-2019 lighting, equipment, people density, and outdoor air defaults with internal unit conversions. Editable via `ashrae-defaults.json`.

### 3. gbXML Export & Post-Processor
- Uses a rollback-safe `TransactionGroup` so temporary analytical models leave the Revit project unchanged.
- Honors First-Level ("Simple") vs. Second-Level boundary selection.
- Post-processes gbXML via `GbXmlPostProcessor` with interactive approval:
  - Fixes missing/invalid space IDs and control characters in CADObjectIds
  - Maps `spaceType` to legal gbXML enum values (exact match first, then longest key; consolidated summary row for unmapped types)
  - Resolves broken `constructionIdRef` values only against real `<Construction>` elements present in the file (never writes dangling defaults)
  - Unit-aware micro-sliver detection (`RectangularGeometry` and 3D `PolyLoop`) with `<SpaceBoundary>` cleanup

### 4. HAP Load Importer (HAP → Revit)
- Parses CSV/TSV/delimited HAP exports with quoted-field support, BOM handling, culture-safe numbers (`1,234.5` & `1.234,5`), ranked header matching, and header unit auto-detection (`CFM`, `L/s`, `Btu/h`, `MBH`, `Tons`, `kW`, `W`).
- Converts all values accurately to/from Revit internal units (`UnitConverter`).
- Flags >50% changes, ambiguous names, unmatched rows, and read-only parameters for explicit review.
- Every automated action generates an HTML audit report and logs failures to `%APPDATA%\HAPSync\hapsync.log`.

## Configuration Files (`%APPDATA%\HAPSync\`)
- `space-validation-config.json` — Required space parameters checked by `SpaceValidator`
- `export-mapping-config.json` — Space type enum and default construction keyword mappings
- `load-import-config.json` — Target Revit parameter names and fallback units for load import
- `ashrae-defaults.json` — Editable ASHRAE 90.1/62.1 space type defaults table
- `hapsync.log` — Persistent diagnostic log

## Testing
Headless xUnit tests live in `HAPSync.Tests`:
- `GbXmlPostProcessorTests` (unit + golden-file gbXML test)
- `LoadFileParserTests`
- `UnitConversionTests`
- `ASHRAEDefaultsProviderTests`
- `HtmlReportGeneratorTests`

## License
MIT License
