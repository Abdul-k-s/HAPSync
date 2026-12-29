using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using HAPSync.Models;
using HAPSync.Config;

namespace HAPSync.Export;

public class GbXmlPostProcessor
{
    private readonly ExportMappingConfig _mappingConfig;
    private readonly bool _mapSpaceTypes;
    private readonly bool _removeMicroSlivers;

    public GbXmlPostProcessor(ExportMappingConfig mappingConfig, bool mapSpaceTypes, bool removeMicroSlivers = true)
    {
        _mappingConfig = mappingConfig;
        _mapSpaceTypes = mapSpaceTypes;
        _removeMicroSlivers = removeMicroSlivers;
    }

    public List<ProposedAction> Process(XDocument doc, List<string>? warnings = null)
    {
        XNamespace ns = "http://www.gbxml.org/schema";
        var actions = new List<ProposedAction>();

        GatherSpaceIdFixes(doc, ns, actions);
        GatherSurfaceAdjacenciesFixes(doc, ns, actions, warnings);
        GatherCadObjectIdsFixes(doc, ns, actions);
        GatherSpaceTypeMappingsFixes(doc, ns, actions, warnings);
        GatherConstructionReferencesFixes(doc, ns, actions, warnings);
        GatherZoneDefinitionsFixes(doc, ns, actions, warnings);
        if (_removeMicroSlivers)
            GatherMicroSliversFixes(doc, ns, actions, warnings);

        return actions;
    }

    public static string? GetBestMapping(string original, Dictionary<string, string> mappings)
    {
        if (string.IsNullOrWhiteSpace(original) || mappings.Count == 0) return null;

        // 1. Exact match first
        var exact = mappings.Keys.FirstOrDefault(k => k.Equals(original, StringComparison.OrdinalIgnoreCase));
        if (exact != null) return mappings[exact];

        // 2. Longest substring match
        var longest = mappings.Keys
            .Where(k => !string.IsNullOrEmpty(k) && original.Contains(k, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(k => k.Length)
            .FirstOrDefault();

        return longest != null ? mappings[longest] : null;
    }

    private void GatherSpaceIdFixes(XDocument doc, XNamespace ns, List<ProposedAction> actions)
    {
        var spaces = doc.Descendants(ns + "Space").ToList();
        int idVal = 1;

        foreach (var space in spaces)
        {
            var idAttr = space.Attribute("id");
            if (idAttr == null || string.IsNullOrWhiteSpace(idAttr.Value) || idAttr.Value.Any(c => !char.IsLetterOrDigit(c) && c != '-'))
            {
                var newId = $"space-{idVal}";
                actions.Add(new ProposedAction
                {
                    Category = "Space",
                    ElementName = space.Element(ns + "Name")?.Value ?? space.Attribute("name")?.Value ?? "Unnamed Space",
                    Description = "Missing or invalid space ID",
                    OldValue = idAttr?.Value ?? "<null>",
                    NewValue = newId,
                    ApplyAction = () => space.SetAttributeValue("id", newId)
                });
            }
            idVal++;
        }
    }

    private void GatherSurfaceAdjacenciesFixes(XDocument doc, XNamespace ns, List<ProposedAction> actions, List<string>? warnings)
    {
        var spaces = doc.Descendants(ns + "Space")
            .Select(s => s.Attribute("id")?.Value)
            .Where(id => !string.IsNullOrEmpty(id))
            .ToHashSet();

        var surfaces = doc.Descendants(ns + "Surface").ToList();
        var exteriorTypes = new[] { "ExteriorWall", "Roof", "SlabOnGrade", "UndergroundWall", "UndergroundSlab", "RaisedFloor" };

        foreach (var surface in surfaces)
        {
            var adjacencies = surface.Elements(ns + "AdjacentSpaceId").ToList();
            var surfaceType = surface.Attribute("surfaceType")?.Value ?? "";
            var surfaceId = surface.Attribute("id")?.Value ?? "Unnamed Surface";

            bool isExterior = exteriorTypes.Contains(surfaceType, StringComparer.OrdinalIgnoreCase);

            if (isExterior && adjacencies.Count > 1)
            {
                var toRemove = adjacencies.Skip(1).ToList();
                foreach (var adjacency in toRemove)
                {
                    var spaceRef = adjacency.Attribute("spaceIdRef")?.Value ?? "<none>";
                    warnings?.Add($"Exterior surface '{surfaceId}' has extra adjacent space '{spaceRef}'.");
                    actions.Add(new ProposedAction
                    {
                        Category = "Surface Adjacency",
                        ElementName = surfaceId,
                        Description = "Exterior surface has multiple adjacent spaces",
                        OldValue = spaceRef,
                        NewValue = "<remove>",
                        NeedsReview = true,
                        IsApproved = false,
                        ApplyAction = () => adjacency.Remove()
                    });
                }
            }

            foreach (var adjacency in adjacencies.ToList())
            {
                var spaceRef = adjacency.Attribute("spaceIdRef")?.Value;
                if (!string.IsNullOrEmpty(spaceRef) && !spaces.Contains(spaceRef))
                {
                    warnings?.Add($"Surface '{surfaceId}' references missing space '{spaceRef}'.");
                    actions.Add(new ProposedAction
                    {
                        Category = "Surface Adjacency",
                        ElementName = surfaceId,
                        Description = "Invalid adjacent space reference",
                        OldValue = spaceRef,
                        NewValue = "<remove>",
                        NeedsReview = true,
                        ApplyAction = () => adjacency.Remove()
                    });
                }
            }
        }
    }

    private void GatherCadObjectIdsFixes(XDocument doc, XNamespace ns, List<ProposedAction> actions)
    {
        var cadObjectIds = doc.Descendants(ns + "CADObjectId").ToList();
        foreach (var cadObj in cadObjectIds)
        {
            string val = cadObj.Value ?? "";
            if (string.IsNullOrWhiteSpace(val))
            {
                actions.Add(new ProposedAction
                {
                    Category = "CAD Object",
                    ElementName = cadObj.Parent?.Attribute("id")?.Value ?? "Unknown Element",
                    Description = "Empty CAD object ID",
                    OldValue = "<empty>",
                    NewValue = "<remove>",
                    ApplyAction = () => cadObj.Remove()
                });
            }
            else if (val.Contains('\0') || val.Contains('\x1f'))
            {
                string cleaned = val.Replace("\0", "").Replace("\x1f", "_");
                actions.Add(new ProposedAction
                {
                    Category = "CAD Object",
                    ElementName = cadObj.Parent?.Attribute("id")?.Value ?? "Unknown Element",
                    Description = "Sanitize control characters in CAD object ID",
                    OldValue = val,
                    NewValue = cleaned,
                    ApplyAction = () => cadObj.Value = cleaned
                });
            }
        }
    }

    private void GatherSpaceTypeMappingsFixes(XDocument doc, XNamespace ns, List<ProposedAction> actions, List<string>? warnings)
    {
        if (!_mapSpaceTypes) return;

        var spaces = doc.Descendants(ns + "Space").ToList();
        var unmappedTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int unmappedSpaceCount = 0;

        foreach (var space in spaces)
        {
            var typeAttr = space.Attribute("spaceType");
            string currentSpaceType = typeAttr?.Value ?? "";
            string spaceName = space.Element(ns + "Name")?.Value ?? space.Attribute("name")?.Value ?? "";
            string elementLabel = !string.IsNullOrEmpty(spaceName) ? spaceName : (space.Attribute("id")?.Value ?? "Space");

            if (!string.IsNullOrWhiteSpace(currentSpaceType) &&
                !currentSpaceType.Equals("NoSpaceType", StringComparison.OrdinalIgnoreCase) &&
                ExportMappingConfig.ValidGbXmlSpaceTypes.Contains(currentSpaceType))
            {
                continue;
            }

            string source = !string.IsNullOrWhiteSpace(currentSpaceType) && !currentSpaceType.Equals("NoSpaceType", StringComparison.OrdinalIgnoreCase)
                ? currentSpaceType
                : spaceName;

            if (string.IsNullOrWhiteSpace(source)) continue;

            var mappedType = GetBestMapping(source, _mappingConfig.SpaceTypeMappings);

            if (mappedType != null &&
                ExportMappingConfig.ValidGbXmlSpaceTypes.Contains(mappedType) &&
                !mappedType.Equals(currentSpaceType, StringComparison.OrdinalIgnoreCase))
            {
                actions.Add(new ProposedAction
                {
                    Category = "Space Type Mapping",
                    ElementName = elementLabel,
                    Description = "Map space type to valid gbXML/HAP enum",
                    OldValue = string.IsNullOrEmpty(currentSpaceType) ? "<none>" : currentSpaceType,
                    NewValue = mappedType,
                    ApplyAction = () => space.SetAttributeValue("spaceType", mappedType)
                });
            }
            else if (mappedType == null)
            {
                unmappedTypes.Add(source);
                unmappedSpaceCount++;
            }
        }

        if (unmappedSpaceCount > 0)
        {
            var sampleList = string.Join(", ", unmappedTypes.Take(5));
            string suffix = unmappedTypes.Count > 5 ? $" (+{unmappedTypes.Count - 5} more)" : "";
            string msg = $"{unmappedSpaceCount} space(s) have unmapped space types: {sampleList}{suffix}. Add mappings in export-mapping-config.json.";
            warnings?.Add(msg);
            actions.Add(new ProposedAction
            {
                Category = "Space Type Mapping",
                ElementName = $"{unmappedSpaceCount} Space(s)",
                Description = msg,
                OldValue = sampleList,
                NewValue = "<needs review>",
                NeedsReview = true,
                IsApproved = false,
                ApplyAction = null
            });
        }
    }

    private void GatherConstructionReferencesFixes(XDocument doc, XNamespace ns, List<ProposedAction> actions, List<string>? warnings)
    {
        var constructionElements = doc.Descendants(ns + "Construction").ToList();
        var constructionIds = constructionElements
            .Select(c => c.Attribute("id")?.Value)
            .Where(id => !string.IsNullOrEmpty(id))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var surfaces = doc.Descendants(ns + "Surface").ToList();

        foreach (var surface in surfaces)
        {
            var constructionRef = surface.Attribute("constructionIdRef")?.Value;
            var surfaceId = surface.Attribute("id")?.Value ?? "Surface";

            if (!string.IsNullOrEmpty(constructionRef) && !constructionIds.Contains(constructionRef))
            {
                var surfaceType = surface.Attribute("surfaceType")?.Value ?? "";
                string configured = GetBestMapping(surfaceType, _mappingConfig.DefaultConstructions) ?? "";

                string? resolvedId = null;
                if (!string.IsNullOrEmpty(configured) && constructionIds.Contains(configured))
                {
                    resolvedId = constructionElements
                        .First(c => string.Equals(c.Attribute("id")?.Value, configured, StringComparison.OrdinalIgnoreCase))
                        .Attribute("id")!.Value;
                }
                else if (!string.IsNullOrEmpty(configured))
                {
                    var match = constructionElements.FirstOrDefault(c =>
                        (c.Attribute("id")?.Value?.Contains(configured, StringComparison.OrdinalIgnoreCase) ?? false) ||
                        (c.Element(ns + "Name")?.Value?.Contains(configured, StringComparison.OrdinalIgnoreCase) ?? false));
                    resolvedId = match?.Attribute("id")?.Value;
                }

                bool resolved = !string.IsNullOrEmpty(resolvedId);
                if (!resolved)
                {
                    warnings?.Add($"Surface '{surfaceId}' has invalid constructionIdRef '{constructionRef}' with no matching Construction in file.");
                }

                actions.Add(new ProposedAction
                {
                    Category = "Construction",
                    ElementName = surfaceId,
                    Description = resolved
                        ? "Replace invalid construction reference with matching file construction"
                        : $"Invalid construction reference '{constructionRef}' (no matching construction in file)",
                    OldValue = constructionRef,
                    NewValue = resolved ? resolvedId! : "<needs review>",
                    NeedsReview = !resolved,
                    IsApproved = resolved,
                    ApplyAction = resolved ? () => surface.SetAttributeValue("constructionIdRef", resolvedId!) : (Action?)null
                });
            }
        }
    }

    private void GatherZoneDefinitionsFixes(XDocument doc, XNamespace ns, List<ProposedAction> actions, List<string>? warnings)
    {
        var zones = doc.Descendants(ns + "Zone").ToList();
        var spaces = doc.Descendants(ns + "Space").ToList();

        var zoneIds = zones
            .Select(z => z.Attribute("id")?.Value)
            .Where(id => !string.IsNullOrEmpty(id))
            .ToHashSet();

        foreach (var space in spaces)
        {
            var zoneRef = space.Attribute("zoneIdRef")?.Value;
            var spaceLabel = space.Element(ns + "Name")?.Value ?? space.Attribute("name")?.Value ?? space.Attribute("id")?.Value ?? "Space";

            if (!string.IsNullOrEmpty(zoneRef) && !zoneIds.Contains(zoneRef))
            {
                warnings?.Add($"Space '{spaceLabel}' references invalid zone '{zoneRef}'.");
                actions.Add(new ProposedAction
                {
                    Category = "Zone",
                    ElementName = spaceLabel,
                    Description = "Invalid zone reference removed",
                    OldValue = zoneRef,
                    NewValue = "<remove>",
                    ApplyAction = () => space.SetAttributeValue("zoneIdRef", null)
                });
            }
            else if (string.IsNullOrEmpty(zoneRef))
            {
                warnings?.Add($"Space '{spaceLabel}' has no zone assignment.");
                actions.Add(new ProposedAction
                {
                    Category = "Zone",
                    ElementName = spaceLabel,
                    Description = "Space is unzoned. Assign to a zone in Revit for HAP.",
                    OldValue = "<none>",
                    NewValue = "<needs review>",
                    NeedsReview = true,
                    IsApproved = false,
                    ApplyAction = null
                });
            }
        }
    }
    private void GatherMicroSliversFixes(XDocument doc, XNamespace ns, List<ProposedAction> actions, List<string>? warnings)
    {
        var gbxml = doc.Element(ns + "gbXML");
        string areaUnit = "SquareFeet";
        double minArea = 0.5;

        if (gbxml != null)
        {
            var lenAttr = gbxml.Attribute("lengthUnit")?.Value ?? "";
            var areaAttr = gbxml.Attribute("areaUnit")?.Value ?? "";

            if (areaAttr.Equals("SquareMeters", StringComparison.OrdinalIgnoreCase) ||
                (string.IsNullOrEmpty(areaAttr) &&
                 (lenAttr.Equals("Meters", StringComparison.OrdinalIgnoreCase) ||
                  lenAttr.Equals("Millimeters", StringComparison.OrdinalIgnoreCase) ||
                  lenAttr.Equals("Centimeters", StringComparison.OrdinalIgnoreCase))))
            {
                areaUnit = "SquareMeters";
                minArea = 0.5 * 0.09290304;
            }
            else if (!string.IsNullOrEmpty(areaAttr))
            {
                areaUnit = areaAttr;
            }
        }

        var surfaces = doc.Descendants(ns + "Surface").ToList();
        foreach (var surface in surfaces)
        {
            double? areaVal = ComputeSurfaceArea(surface, ns);
            if (!areaVal.HasValue || areaVal.Value <= 0 || areaVal.Value >= minArea)
                continue;

            var surfaceId = surface.Attribute("id")?.Value ?? "Surface";
            bool hasOpenings = surface.Elements(ns + "Opening").Any();
            bool isReferencedByBoundary = !string.IsNullOrEmpty(surface.Attribute("id")?.Value) &&
                doc.Descendants(ns + "SpaceBoundary").Any(b => b.Attribute("surfaceIdRef")?.Value == surfaceId);

            bool needsReview = hasOpenings || isReferencedByBoundary;
            warnings?.Add($"Micro-sliver surface '{surfaceId}' ({areaVal.Value:F3} {areaUnit}) detected.");

            actions.Add(new ProposedAction
            {
                Category = "Geometry",
                ElementName = surfaceId,
                Description = $"Micro-sliver surface ({areaVal.Value:F3} {areaUnit} < {minArea:F3} {areaUnit})",
                OldValue = areaVal.Value.ToString("F3", System.Globalization.CultureInfo.InvariantCulture),
                NewValue = "<remove>",
                NeedsReview = needsReview,
                IsApproved = !needsReview,
                ApplyAction = () =>
                {
                    surface.Remove();
                    if (!string.IsNullOrEmpty(surfaceId))
                    {
                        var refs = doc.Descendants(ns + "SpaceBoundary")
                            .Where(b => b.Attribute("surfaceIdRef")?.Value == surfaceId)
                            .ToList();
                        foreach (var r in refs) r.Remove();
                    }
                }
            });
        }
    }

    private static double? ComputeSurfaceArea(XElement surface, XNamespace ns)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var style = System.Globalization.NumberStyles.Any;

        var polyLoop = surface.Element(ns + "PlanarGeometry")?.Element(ns + "PolyLoop");
        if (polyLoop != null)
        {
            var points = new List<double[]>();
            foreach (var cp in polyLoop.Elements(ns + "CartesianPoint"))
            {
                var coords = cp.Elements(ns + "Coordinate").ToList();
                if (coords.Count == 3 &&
                    double.TryParse(coords[0].Value, style, inv, out double x) &&
                    double.TryParse(coords[1].Value, style, inv, out double y) &&
                    double.TryParse(coords[2].Value, style, inv, out double z))
                {
                    points.Add([x, y, z]);
                }
            }
            if (points.Count >= 3)
                return CalculateApproxPolygonArea3D(points);
        }

        var rectGeom = surface.Element(ns + "RectangularGeometry");
        if (rectGeom != null)
        {
            var h = rectGeom.Element(ns + "Height");
            var w = rectGeom.Element(ns + "Width");
            if (h != null && w != null &&
                double.TryParse(h.Value, style, inv, out double hv) &&
                double.TryParse(w.Value, style, inv, out double wv))
            {
                return hv * wv;
            }

            var rectArea = rectGeom.Element(ns + "Area");
            if (rectArea != null && double.TryParse(rectArea.Value, style, inv, out double ra))
                return ra;
        }

        var areaEl = surface.Element(ns + "Area");
        if (areaEl != null && double.TryParse(areaEl.Value, style, inv, out double a))
            return a;

        return null;
    }

    private static double CalculateApproxPolygonArea3D(List<double[]> points)
    {
        double[] normal = new double[3];
        for (int i = 0; i < points.Count; i++)
        {
            var p1 = points[i];
            var p2 = points[(i + 1) % points.Count];
            normal[0] += (p1[1] - p2[1]) * (p1[2] + p2[2]);
            normal[1] += (p1[2] - p2[2]) * (p1[0] + p2[0]);
            normal[2] += (p1[0] - p2[0]) * (p1[1] + p2[1]);
        }
        return 0.5 * Math.Sqrt(normal[0] * normal[0] + normal[1] * normal[1] + normal[2] * normal[2]);
    }
}

