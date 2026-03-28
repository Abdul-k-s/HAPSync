# HAPSync - Revit to Carrier HAP Integration

A Revit 2025 add-in that validates models and exports optimized gbXML files for Carrier HAP (Hourly Analysis Program).

## Features

### Pre-Processor (Model Validation)
Validates your Revit model before export to ensure clean gbXML import into HAP:

| Validator | Checks |
|-----------|--------|
| **Space Validator** | Unbounded spaces, zero-volume spaces, unplaced spaces, overlapping spaces |
| **Zone Validator** | Unzoned spaces, empty zones, zone naming consistency |
| **Plenum Validator** | Plenum identification, zone separation, reasonable heights |
| **Building Envelope** | Wall/roof/floor thermal properties, window properties, analytical surfaces |
| **Construction** | Material thermal properties, space types, analytical constructions |

After validation, export a detailed **HTML report** for review.

### gbXML Export
Enhanced gbXML export with HAP-specific optimizations:

- Fix invalid space/zone references
- Map Revit space types to HAP equivalents
- Clean up construction references  
- Remove invalid CAD object IDs
- Option to launch HAP directly after export

## Requirements

- Revit 2025
- .NET 8.0 SDK (for building)
- Carrier HAP v6.2 or later (for import)

## Installation

### Build from Source

1. Open `HAPSync.sln` in Visual Studio 2022
2. Ensure Revit 2025 API references resolve (update paths in `.csproj` if needed)
3. Build in Release mode
4. Copy output files to Revit add-ins folder:

```
%APPDATA%\Autodesk\Revit\Addins\2025\
├── HAPSync.dll
└── HAPSync.addin
```

### Manual Installation

Copy the following to `%APPDATA%\Autodesk\Revit\Addins\2025\`:
- `HAPSync.dll`
- `HAPSync.addin`

## Usage

After installation, a new **HAP Sync** tab appears in Revit's ribbon:

### Validate Model
1. Open your Revit model
2. Go to **HAP Sync** → **Pre-Processor** → **Validate Model**
3. Review the validation results
4. Click **Export HTML Report** for a detailed report

### Export gbXML
1. Validate your model first (recommended)
2. Go to **HAP Sync** → **Export** → **Export gbXML**
3. Choose export options
4. Select output location
5. Optionally launch HAP directly

## Project Structure

```
HAPSync/
├── App.cs                      # Ribbon UI setup
├── Commands/
│   ├── HAPPreProcessorCommand.cs   # Validation command
│   └── ExportGbXmlCommand.cs       # Export command
├── Validators/
│   ├── IModelValidator.cs          # Validator interface
│   ├── ValidationResult.cs         # Result types
│   ├── SpaceValidator.cs
│   ├── ZoneValidator.cs
│   ├── PlenumValidator.cs
│   ├── BuildingEnvelopeValidator.cs
│   └── ConstructionValidator.cs
├── Export/
│   └── GbXmlExporter.cs           # gbXML export with fixes
├── Reports/
│   └── HtmlReportGenerator.cs     # HTML report generation
├── HAPSync.csproj
├── HAPSync.addin
└── HAPSync.sln
```

## Workflow

```
┌─────────────────────────────────────────────────────────────┐
│                     Revit Model                              │
└─────────────────────┬───────────────────────────────────────┘
                      │
                      ▼
┌─────────────────────────────────────────────────────────────┐
│              HAPSync Pre-Processor                           │
│  • Validate spaces, zones, plenums                          │
│  • Check thermal properties                                  │
│  • Generate HTML report                                      │
└─────────────────────┬───────────────────────────────────────┘
                      │
                      ▼
┌─────────────────────────────────────────────────────────────┐
│              HAPSync gbXML Export                            │
│  • Enhanced Revit gbXML export                              │
│  • Post-process fixes for HAP compatibility                 │
│  • Space type mapping                                        │
└─────────────────────┬───────────────────────────────────────┘
                      │
                      ▼
┌─────────────────────────────────────────────────────────────┐
│                   Carrier HAP                                │
│  • Import gbXML                                              │
│  • Run load calculations                                     │
│  • Energy analysis                                           │
└─────────────────────────────────────────────────────────────┘
```

## Future Enhancements

- **Project 3: HAP Load Sync** - Import HAP results back into Revit (CFM, loads, equipment sizes)
- Additional validators (systems, schedules, internal loads)
- Batch validation for multiple models

## License

MIT License

## Support

For Carrier HAP support: [email protected] or 800-253-1794
