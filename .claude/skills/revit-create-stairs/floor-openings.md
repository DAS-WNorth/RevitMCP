# Floor Openings for Stairs

This document explains how to create floor openings for stairs with proper headroom clearance.

## Why Floor Openings Are Needed

When stairs pass through a floor to reach an upper level, they require an opening in the floor to allow passage. The opening must provide adequate headroom clearance for a person walking up the stairs.

**Standard headroom clearance:** 2.0m minimum, 2.1m comfortable (in this project: 1.8m used)

## Headroom Calculation Concept

As a person walks up the stairs, their head rises. At some point along the stair run, their head will reach the elevation of the floor above minus the headroom clearance. From that point forward, an opening is required.

**Formula:**
```
criticalElevation = floorElevation - headroomClearance
distanceAlongRun = (criticalElevation - baseElevation) / riseRate
openingStartY = stairMinY + distanceAlongRun
openingEndY = stairMaxY (flush with top of stairs)
```

## Complete Floor Opening Example

```csharp
// Get stairs and floor
var stairs = new FilteredElementCollector(doc)
    .OfCategory(BuiltInCategory.OST_Stairs)
    .WhereElementIsNotElementType()
    .FirstOrDefault();

var floor = new FilteredElementCollector(doc)
    .OfCategory(BuiltInCategory.OST_Floors)
    .WhereElementIsNotElementType()
    .FirstOrDefault() as Floor;

// Get stair bounding box
BoundingBoxXYZ stairBbox = stairs.get_BoundingBox(null);

// Get levels
var levels = new FilteredElementCollector(doc)
    .OfClass(typeof(Level))
    .Cast<Level>()
    .OrderBy(l => l.Elevation)
    .ToList();

var level1 = levels[0];
var level2 = levels[1]; // Floor level

// Calculate headroom clearance
double headroomClearance = 1.8 * 3.28084; // 1.8m in feet

// Floor bottom elevation (where floor starts)
double floorBottomElevation = level2.Elevation;

// Critical elevation (where head would hit floor)
double criticalElevation = floorBottomElevation - headroomClearance;

// Stair rise rate
double stairRise = stairBbox.Max.Z - stairBbox.Min.Z;
double stairRun = stairBbox.Max.Y - stairBbox.Min.Y;
double riseRate = stairRise / stairRun;

// Calculate Y position where stairs reach critical elevation
double elevationDiff = criticalElevation - level1.Elevation;
double criticalRunDistance = elevationDiff / riseRate;
double openingMinY = stairBbox.Min.Y + criticalRunDistance;
double openingMaxY = stairBbox.Max.Y; // Flush with stair top

// Opening dimensions match stair width exactly
double openingMinX = stairBbox.Min.X;
double openingMaxX = stairBbox.Max.X;

// Create floor opening
using (Transaction trans = new Transaction(doc, "Create Floor Opening"))
{
    trans.Start();

    CurveArray openingProfile = new CurveArray();

    XYZ p1 = new XYZ(openingMinX, openingMinY, level2.Elevation);
    XYZ p2 = new XYZ(openingMaxX, openingMinY, level2.Elevation);
    XYZ p3 = new XYZ(openingMaxX, openingMaxY, level2.Elevation);
    XYZ p4 = new XYZ(openingMinX, openingMaxY, level2.Elevation);

    openingProfile.Append(Line.CreateBound(p1, p2));
    openingProfile.Append(Line.CreateBound(p2, p3));
    openingProfile.Append(Line.CreateBound(p3, p4));
    openingProfile.Append(Line.CreateBound(p4, p1));

    doc.Create.NewOpening(floor, openingProfile, true);

    trans.Commit();
}

// Report opening dimensions
double openingWidthMm = (openingMaxX - openingMinX) * 304.8;
double openingLengthMm = (openingMaxY - openingMinY) * 304.8;

return $"Floor opening created:\n" +
       $"Width: {openingWidthMm:F0}mm (matches stair width)\n" +
       $"Length: {openingLengthMm:F0}mm\n" +
       $"From Y: {openingMinY*304.8:F0}mm to {openingMaxY*304.8:F0}mm\n" +
       $"Headroom clearance: 1.8m provided";
```

## Calculation Breakdown

**Step 1: Determine floor elevation**
```csharp
double floorBottomElevation = level2.Elevation; // Bottom of floor slab
```

**Step 2: Calculate critical elevation**
```csharp
double headroomClearance = 1.8 * 3.28084; // 1.8m = 5.906 feet
double criticalElevation = floorBottomElevation - headroomClearance;

// Example: Floor at 2700mm (8.858 feet), headroom 1.8m (5.906 feet)
// Critical elevation = 8.858 - 5.906 = 2.952 feet = 900mm
```

**Step 3: Calculate stair rise rate**
```csharp
double stairRise = stairBbox.Max.Z - stairBbox.Min.Z; // 2947mm = 9.67 feet
double stairRun = stairBbox.Max.Y - stairBbox.Min.Y; // 4273mm = 14.02 feet
double riseRate = stairRise / stairRun; // 0.690

// This means: for every 1 foot along Y, stairs rise 0.690 feet in Z
```

**Step 4: Find where stairs reach critical elevation**
```csharp
double elevationDiff = criticalElevation - level1.Elevation;
// Example: 2.952 feet - 0 = 2.952 feet

double criticalRunDistance = elevationDiff / riseRate;
// Example: 2.952 / 0.690 = 4.28 feet = 1304mm

double openingMinY = stairBbox.Min.Y + criticalRunDistance;
// Example: 1310mm + 1304mm = 2614mm
```

**Step 5: Opening dimensions**
```csharp
// X dimensions: match stair width exactly
double openingMinX = stairBbox.Min.X; // 310mm
double openingMaxX = stairBbox.Max.X; // 1410mm

// Y dimensions: from critical point to stair end
double openingMinY = /* calculated above */; // 2614mm
double openingMaxY = stairBbox.Max.Y; // 5630mm (flush with stair top)
```

## Adjusting Opening Width

**Important:** Opening should match stair bounding box exactly, NOT add extra for stringers.

**Wrong:**
```csharp
// DON'T add extra width beyond stair bounding box
double openingMaxX = stairBbox.Max.X + stringerWidth; // TOO WIDE
```

**Correct:**
```csharp
// Match stair bounding box exactly
double openingMinX = stairBbox.Min.X;
double openingMaxX = stairBbox.Max.X;
```

## Verifying Opening Alignment

```csharp
// Get opening
var opening = new FilteredElementCollector(doc)
    .OfCategory(BuiltInCategory.OST_FloorOpening)
    .WhereElementIsNotElementType()
    .FirstOrDefault();

if (opening != null)
{
    BoundingBoxXYZ openingBbox = opening.get_BoundingBox(null);

    // Compare with stair bounding box
    double xDiffMin = Math.Abs(openingBbox.Min.X - stairBbox.Min.X) * 304.8;
    double xDiffMax = Math.Abs(openingBbox.Max.X - stairBbox.Max.X) * 304.8;
    double yDiffMax = Math.Abs(openingBbox.Max.Y - stairBbox.Max.Y) * 304.8;

    return $"Opening alignment:\n" +
           $"X min difference: {xDiffMin:F1}mm (should be 0)\n" +
           $"X max difference: {xDiffMax:F1}mm (should be 0)\n" +
           $"Y max difference: {yDiffMax:F1}mm (should be 0)";
}
```

## Common Opening Issues

### Issue 1: Gap at Stair Top
**Symptom:** Gap between opening edge and stair top
**Cause:** `openingMaxY` not set to `stairBbox.Max.Y`
**Solution:** Use `openingMaxY = stairBbox.Max.Y` exactly

### Issue 2: Opening Too Wide
**Symptom:** Opening extends beyond stair edges
**Cause:** Added extra width (like stringer width)
**Solution:** Use `stairBbox.Min.X` and `stairBbox.Max.X` exactly

### Issue 3: Insufficient Headroom
**Symptom:** Person hits head before reaching top
**Cause:** Headroom clearance too small or calculation error
**Solution:** Verify `criticalElevation` calculation and ensure 1.8m minimum

## Pattern: Delete and Recreate Opening

```csharp
// Delete existing opening
var existingOpening = new FilteredElementCollector(doc)
    .OfCategory(BuiltInCategory.OST_FloorOpening)
    .WhereElementIsNotElementType()
    .FirstOrDefault();

if (existingOpening != null)
{
    using (Transaction trans = new Transaction(doc, "Delete Old Opening"))
    {
        trans.Start();
        doc.Delete(existingOpening.Id);
        trans.Commit();
    }
}

// Create new opening
// ... (creation code as above)
```

## Best Practices

1. **Match stair bounding box** for X dimensions (width)
2. **Calculate headroom properly** using rise rate
3. **Make opening flush with stair top** (openingMaxY = stairMaxY)
4. **Use adequate headroom** (minimum 1.8m, comfortable 2.0m)
5. **Verify after creation** using bounding box comparison
6. **Delete old opening first** when recreating
