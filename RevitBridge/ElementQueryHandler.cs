using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace RevitBridge
{
    public class ElementInfo
    {
        public long id { get; set; }
        public string name { get; set; }
        public string category { get; set; }
        public string type_name { get; set; }
        public string family_name { get; set; }
        public long type_id { get; set; }
        public LocationInfo location { get; set; }
        public BoundingBoxInfo bounding_box { get; set; }
        public PointInfo orientation { get; set; }
        public PointInfo facing_orientation { get; set; }
        public PointInfo hand_orientation { get; set; }
    }

    public class LocationInfo
    {
        public string type { get; set; }
        public PointInfo point { get; set; }
        public PointInfo start { get; set; }
        public PointInfo end { get; set; }
    }

    public class PointInfo
    {
        public double x { get; set; }
        public double y { get; set; }
        public double z { get; set; }
    }

    public class BoundingBoxInfo
    {
        public PointInfo min { get; set; }
        public PointInfo max { get; set; }
    }

    public class ElementQueryResult
    {
        public int count { get; set; }
        public List<ElementInfo> elements { get; set; }
    }

    public class ElementQueryHandler
    {
        private readonly UIApplication _uiapp;

        public ElementQueryHandler(UIApplication uiapp)
        {
            _uiapp = uiapp;
        }

        public ElementQueryResult Query(string category, string typeName)
        {
            Document doc = _uiapp.ActiveUIDocument?.Document;
            if (doc == null)
            {
                throw new InvalidOperationException("No active document");
            }

            // Start with all elements that are not element types
            FilteredElementCollector collector = new FilteredElementCollector(doc)
                .WhereElementIsNotElementType();

            // Apply category filter if specified
            if (!string.IsNullOrEmpty(category))
            {
                var builtInCategory = GetBuiltInCategory(category);
                if (builtInCategory.HasValue)
                {
                    collector = collector.OfCategory(builtInCategory.Value);
                }
                else
                {
                    // If category not found, return empty result
                    return new ElementQueryResult { count = 0, elements = new List<ElementInfo>() };
                }
            }

            // Get elements and apply type name filter if specified
            IEnumerable<Element> elements = collector.ToElements();

            if (!string.IsNullOrEmpty(typeName))
            {
                string pattern = WildcardToRegex(typeName);
                Regex regex = new Regex(pattern, RegexOptions.IgnoreCase);

                elements = elements.Where(e =>
                {
                    ElementType type = doc.GetElement(e.GetTypeId()) as ElementType;
                    if (type != null)
                    {
                        // Check both type name and family name
                        if (regex.IsMatch(type.Name))
                            return true;

                        if (type.FamilyName != null && regex.IsMatch(type.FamilyName))
                            return true;
                    }
                    return false;
                });
            }

            // Convert to ElementInfo objects
            var elementInfos = elements.Select(e => CreateElementInfo(e, doc)).ToList();

            return new ElementQueryResult
            {
                count = elementInfos.Count,
                elements = elementInfos
            };
        }

        public ElementQueryResult QuerySelected()
        {
            UIDocument uidoc = _uiapp.ActiveUIDocument;
            if (uidoc == null)
            {
                throw new InvalidOperationException("No active document");
            }

            Document doc = uidoc.Document;

            // Get selected element IDs
            var selectedIds = uidoc.Selection.GetElementIds();

            // Convert IDs to elements
            var elements = selectedIds
                .Select(id => doc.GetElement(id))
                .Where(e => e != null)
                .ToList();

            // Convert to ElementInfo objects
            var elementInfos = elements.Select(e => CreateElementInfo(e, doc)).ToList();

            return new ElementQueryResult
            {
                count = elementInfos.Count,
                elements = elementInfos
            };
        }

        private ElementInfo CreateElementInfo(Element element, Document doc)
        {
            var info = new ElementInfo
            {
                id = element.Id.Value,
                name = element.Name ?? "",
                category = element.Category?.Name ?? "Unknown",
                type_id = element.GetTypeId().Value
            };

            // Get type and family information
            ElementType type = doc.GetElement(element.GetTypeId()) as ElementType;
            if (type != null)
            {
                info.type_name = type.Name ?? "";
                info.family_name = type.FamilyName ?? "";
            }
            else
            {
                info.type_name = "";
                info.family_name = "";
            }

            // Get location information
            info.location = GetLocationInfo(element);

            // Get bounding box
            info.bounding_box = GetBoundingBoxInfo(element);

            // Get orientation information
            GetOrientationInfo(element, ref info);

            return info;
        }

        private LocationInfo GetLocationInfo(Element element)
        {
            Location location = element.Location;
            if (location == null)
            {
                return new LocationInfo { type = "none" };
            }

            if (location is LocationPoint locationPoint)
            {
                XYZ point = locationPoint.Point;
                return new LocationInfo
                {
                    type = "point",
                    point = new PointInfo { x = point.X, y = point.Y, z = point.Z }
                };
            }

            if (location is LocationCurve locationCurve)
            {
                Curve curve = locationCurve.Curve;
                XYZ start = curve.GetEndPoint(0);
                XYZ end = curve.GetEndPoint(1);
                return new LocationInfo
                {
                    type = "curve",
                    start = new PointInfo { x = start.X, y = start.Y, z = start.Z },
                    end = new PointInfo { x = end.X, y = end.Y, z = end.Z }
                };
            }

            return new LocationInfo { type = "none" };
        }

        private BoundingBoxInfo GetBoundingBoxInfo(Element element)
        {
            BoundingBoxXYZ bbox = element.get_BoundingBox(null);
            if (bbox == null)
            {
                return null;
            }

            return new BoundingBoxInfo
            {
                min = new PointInfo { x = bbox.Min.X, y = bbox.Min.Y, z = bbox.Min.Z },
                max = new PointInfo { x = bbox.Max.X, y = bbox.Max.Y, z = bbox.Max.Z }
            };
        }

        private void GetOrientationInfo(Element element, ref ElementInfo info)
        {
            // Check for Wall.Orientation
            if (element is Wall wall)
            {
                info.orientation = new PointInfo
                {
                    x = wall.Orientation.X,
                    y = wall.Orientation.Y,
                    z = wall.Orientation.Z
                };
            }
            // Check for FamilyInstance (doors, windows, etc.)
            else if (element is FamilyInstance familyInstance)
            {
                if (familyInstance.FacingOrientation != null)
                {
                    info.facing_orientation = new PointInfo
                    {
                        x = familyInstance.FacingOrientation.X,
                        y = familyInstance.FacingOrientation.Y,
                        z = familyInstance.FacingOrientation.Z
                    };
                }

                if (familyInstance.HandOrientation != null)
                {
                    info.hand_orientation = new PointInfo
                    {
                        x = familyInstance.HandOrientation.X,
                        y = familyInstance.HandOrientation.Y,
                        z = familyInstance.HandOrientation.Z
                    };
                }
            }
        }

        private BuiltInCategory? GetBuiltInCategory(string categoryName)
        {
            // Try to parse as BuiltInCategory enum
            // Note: Category names may not exactly match enum names, so we try common mappings
            var mappings = new Dictionary<string, BuiltInCategory>(StringComparer.OrdinalIgnoreCase)
            {
                { "Walls", BuiltInCategory.OST_Walls },
                { "Doors", BuiltInCategory.OST_Doors },
                { "Windows", BuiltInCategory.OST_Windows },
                { "Floors", BuiltInCategory.OST_Floors },
                { "Roofs", BuiltInCategory.OST_Roofs },
                { "Ceilings", BuiltInCategory.OST_Ceilings },
                { "Furniture", BuiltInCategory.OST_Furniture },
                { "Columns", BuiltInCategory.OST_Columns },
                { "StructuralColumns", BuiltInCategory.OST_StructuralColumns },
                { "StructuralFraming", BuiltInCategory.OST_StructuralFraming },
                { "Stairs", BuiltInCategory.OST_Stairs },
                { "Railings", BuiltInCategory.OST_Railings },
                { "Rooms", BuiltInCategory.OST_Rooms },
                { "Spaces", BuiltInCategory.OST_MEPSpaces },
                { "Areas", BuiltInCategory.OST_Areas },
                { "GenericModels", BuiltInCategory.OST_GenericModel },
                { "Lines", BuiltInCategory.OST_Lines },
                { "Grids", BuiltInCategory.OST_Grids },
                { "Levels", BuiltInCategory.OST_Levels }
            };

            if (mappings.TryGetValue(categoryName, out BuiltInCategory category))
            {
                return category;
            }

            return null;
        }

        private string WildcardToRegex(string wildcard)
        {
            // Escape regex special characters except * and ?
            string pattern = Regex.Escape(wildcard);

            // Replace escaped wildcards with regex equivalents
            pattern = pattern.Replace(@"\*", ".*").Replace(@"\?", ".");

            // Anchor the pattern
            return "^" + pattern + "$";
        }
    }
}
