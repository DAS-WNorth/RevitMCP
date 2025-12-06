# Stair Dimension Calculations

This document provides detailed calculations for stair dimensions to ensure proper rise, run, and level reaching.

## Standard Stair Ratios

**Common rise/run ratios:**
- Residential: 7" rise / 11" tread
- Commercial: 7" rise / 10" tread
- Maximum rise: typically 7.75"
- Minimum tread: typically 10"

**In metric:**
- Typical rise: 178mm
- Typical tread: 254-279mm
- Rule of thumb: 2×rise + tread ≈ 600-650mm

## Calculating Run Length for Given Rise

**Formula:**
```
runLength = (totalRise / risePerTread) × treadDepth
```

**Example:** Stairs from Level 1 (0mm) to Level 2 Floor Finish (2947mm)
- Total rise: 2947mm = 9.67 feet
- Using 7" rise / 11" tread ratio:
  - Rise per tread: 7" = 0.583 feet
  - Tread depth: 11" = 0.917 feet
- Number of risers: 9.67 / 0.583 = 16.6 risers → round to 17 risers
- Run length: 16 treads × 0.917 = 14.67 feet = 4472mm

**Recommended:** Add margin for safety
- Calculated run: 4472mm
- Actual run: 4500mm (add 28mm margin)

## Example 1: Level 1 to Level 2 (2700mm rise)

```csharp
// Level elevations
double level1Elevation = 0.0;
double level2Elevation = 2700.0 / 304.8; // 2700mm in feet

// Calculate rise
double totalRise = level2Elevation - level1Elevation;

// Standard rise/tread ratio
double risePerTread = 7.0 / 12.0; // 7 inches in feet
double treadDepth = 11.0 / 12.0; // 11 inches in feet

// Calculate number of risers
int numRisers = (int)Math.Ceiling(totalRise / risePerTread); // 16 risers

// Calculate run length
int numTreads = numRisers - 1; // 15 treads
double runLength = numTreads * treadDepth; // 13.75 feet = 4191mm

// Add margin
runLength += 0.5; // Add 6 inches margin = 152mm
// Final run: 14.25 feet = 4343mm
```

## Example 2: Level 1 to Floor Finish Level (2947mm rise)

```csharp
// Level elevations
double level1Elevation = 0.0;
double floorFinishElevation = 2947.0 / 304.8; // 2947mm in feet

// Calculate rise
double totalRise = floorFinishElevation - level1Elevation;

// Standard ratio
double risePerTread = 7.0 / 12.0;
double treadDepth = 11.0 / 12.0;

// Calculate
int numRisers = (int)Math.Ceiling(totalRise / risePerTread); // 17 risers
int numTreads = numRisers - 1; // 16 treads
double runLength = numTreads * treadDepth; // 14.67 feet = 4472mm

// Add margin for floor finish alignment
runLength += 0.5; // Add margin
// Final run: 15.17 feet = 4624mm
```

## Calculating Stair Start and End Positions

**Given:**
- Stair centerline X: 860mm
- Front wall interior face: 310mm
- Desired clearance from front wall: 1000mm
- Calculated run length: 4320mm

**Calculation:**
```csharp
double frontWallInterior = 310.0 / 304.8; // feet
double clearance = 1000.0 / 304.8; // feet
double runLength = 4320.0 / 304.8; // feet

double startY = frontWallInterior + clearance; // 1310mm
double endY = startY + runLength; // 5630mm
```

## Verifying Stair Dimensions After Creation

```csharp
// Get created stairs
var stairs = new FilteredElementCollector(doc)
    .OfCategory(BuiltInCategory.OST_Stairs)
    .WhereElementIsNotElementType()
    .FirstOrDefault();

BoundingBoxXYZ bbox = stairs.get_BoundingBox(null);

// Calculate actual dimensions
double actualRise = (bbox.Max.Z - bbox.Min.Z) * 304.8; // mm
double actualRun = (bbox.Max.Y - bbox.Min.Y) * 304.8; // mm
double actualWidth = (bbox.Max.X - bbox.Min.X) * 304.8; // mm

// Calculate actual rise rate
double riseRate = (bbox.Max.Z - bbox.Min.Z) / (bbox.Max.Y - bbox.Min.Y);

return $"Stair dimensions:\n" +
       $"Rise: {actualRise:F0}mm\n" +
       $"Run: {actualRun:F0}mm\n" +
       $"Width: {actualWidth:F0}mm\n" +
       $"Rise rate: {riseRate:F3}";
```

## Adjusting Run Length If Stairs Don't Reach Level

**Problem:** Warning that stairs don't reach top level elevation

**Diagnosis:**
```csharp
// Check target elevation vs actual stairs top
double targetElevation = topLevel.Elevation;
double stairTop = bbox.Max.Z;
double shortage = (targetElevation - stairTop) * 304.8; // mm

return $"Stairs short by {shortage:F0}mm";
```

**Solution:** Increase run length
```csharp
// Original calculation
double runLength = 4320.0 / 304.8;

// Adjusted calculation based on shortage
double additionalRun = shortage / riseRate;
double newRunLength = (4320.0 + additionalRun * 304.8) / 304.8;

// Example: If short by 247mm at rise rate 0.6
// Additional run = 247 / (0.6 * 304.8) = 1.35 feet = 412mm
// New run length = 4320mm + 412mm = 4732mm
```

## Key Formulas Reference

**Number of risers:**
```
numRisers = ceil(totalRise / risePerTread)
```

**Number of treads:**
```
numTreads = numRisers - 1
```

**Run length:**
```
runLength = numTreads × treadDepth
```

**Rise rate:**
```
riseRate = totalRise / runLength
```

**Elevation at distance:**
```
elevationAtY = baseElevation + (distance × riseRate)
```

**Distance for elevation:**
```
distanceForElevation = (targetElevation - baseElevation) / riseRate
```

## Getting Stringer Width Programmatically

**Important:** Stringer width is not stored directly on the stairs or stairs type. It's stored in the **Support Type** element.

### Complete Pattern

```csharp
// Get stairs element
var stairs = new FilteredElementCollector(doc)
    .OfCategory(BuiltInCategory.OST_Stairs)
    .WhereElementIsNotElementType()
    .FirstOrDefault();

// Get stairs type
ElementId typeId = stairs.GetTypeId();
Element stairsType = doc.GetElement(typeId);

// Get left support type parameter
Parameter leftSupportParam = stairsType.LookupParameter("Left Support Type");

if (leftSupportParam != null && leftSupportParam.HasValue)
{
    ElementId supportTypeId = leftSupportParam.AsElementId();

    if (supportTypeId != ElementId.InvalidElementId)
    {
        Element supportType = doc.GetElement(supportTypeId);

        // Get width parameter from support type
        Parameter widthParam = supportType.LookupParameter("Width");

        if (widthParam != null && widthParam.HasValue)
        {
            double stringerWidthFeet = widthParam.AsDouble();
            double stringerWidthMm = stringerWidthFeet * 304.8;

            return $"Stringer width: {stringerWidthMm:F1}mm";
        }
    }
}
```

### Key Points

1. **Support types** are accessed via parameters on the stairs type:
   - `"Left Support Type"`
   - `"Right Support Type"`
   - `"Middle Support Type"` (if applicable)

2. **The width parameter** is called `"Width"` on the support type element

3. **Support type names** often include the width in the name (e.g., "Stringer-50mm_Width")

4. **Both left and right** stringers may have different widths, check both if needed

### Example: Using Stringer Width in Positioning Calculations

```csharp
// Get stringer width programmatically
ElementId typeId = stairs.GetTypeId();
Element stairsType = doc.GetElement(typeId);
Parameter leftSupportParam = stairsType.LookupParameter("Left Support Type");
ElementId supportTypeId = leftSupportParam.AsElementId();
Element supportType = doc.GetElement(supportTypeId);
Parameter widthParam = supportType.LookupParameter("Width");
double stringerWidth = widthParam.AsDouble(); // in feet

// Use in positioning calculation
double wallInteriorFace = 310.0 / 304.8;
double stairWidth = 1000.0 / 304.8;

// Position stairs flush with wall, accounting for stringer
double centerlineX = wallInteriorFace + (stairWidth / 2.0) + stringerWidth;
```

### Verification

After getting the stringer width, verify it matches expectations:

```csharp
// Compare to stair bounding box width
BoundingBoxXYZ stairBbox = stairs.get_BoundingBox(null);
double boundingBoxWidth = (stairBbox.Max.X - stairBbox.Min.X) * 304.8;
double expectedWidth = (stairWidth + 2 * stringerWidth) * 304.8;

return $"Stringer width: {stringerWidth*304.8:F1}mm\n" +
       $"Bounding box width: {boundingBoxWidth:F1}mm\n" +
       $"Expected width: {expectedWidth:F1}mm";
```

## Best Practices

1. **Always round up risers** - Use `Math.Ceiling()` to ensure sufficient height
2. **Add run margin** - Extra 150-300mm helps ensure stairs reach top
3. **Verify after creation** - Check bounding box against target elevations
4. **Consider floor thickness** - Top level may be floor bottom, not finish
5. **Account for headroom** - If stairs pass through floor, calculate clearance
6. **Use consistent units** - Convert to feet before Revit API calls
7. **Get stringer width programmatically** - Don't assume 50mm, retrieve from support type
