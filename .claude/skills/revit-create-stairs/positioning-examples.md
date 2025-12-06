# Stair Positioning Examples

This document provides complete examples of positioning stairs in various scenarios.

## Example 1: Stairs Flush with West Wall

**Requirement:** Create stairs flush with west wall interior face, 1m clearance from front wall.

**Building specs:**
- West wall interior face: 310mm
- Front wall interior face: 310mm
- Stair width: 1000mm
- Stringer width: 50mm (on each side)

**Calculation:**

Stair edges considering stringers:
- Stair body width: 1000mm
- Left edge of stair body: At wall (310mm)
- Right edge of stair body: 310mm + 1000mm = 1310mm
- Stringer extends 50mm beyond each edge
- Actual bounding box: 310mm to 1360mm (but stringer extends to 310-50=260mm on left, not used here since flush)

For centerline positioning with stringers:
- Wall interior face: 310mm
- Stair width: 1000mm
- Centerline: 310mm + 500mm = 810mm
- **But:** Stringers add 50mm, so actual centerline: 810mm + 50mm = 860mm

**Code:**

```csharp
// Get levels
var levels = new FilteredElementCollector(doc)
    .OfClass(typeof(Level))
    .Cast<Level>()
    .OrderBy(l => l.Elevation)
    .ToList();

var level1 = levels[0];
var level2FloorFinish = levels[2]; // Floor finish level at 2947mm

// Dimensions
double wallInteriorFace = 310.0 / 304.8;
double frontWallFace = 310.0 / 304.8;
double clearance = 1000.0 / 304.8;
double stairWidth = 1000.0 / 304.8;
double stringerWidth = 50.0 / 304.8;

// Position: flush with west wall + stringer offset
double centerlineX = wallInteriorFace + (stairWidth / 2.0) + stringerWidth;

// Y positions: front wall + clearance to start + run length
double startY = frontWallFace + clearance;
double runLength = 4320.0 / 304.8; // Calculated for 2947mm rise
double endY = startY + runLength;

// Create stairs
StairsEditScope stairEdit = new StairsEditScope(doc, "Create Staircase");
ElementId stairsId = stairEdit.Start(level1.Id, level2FloorFinish.Id);

using (Transaction trans = new Transaction(doc, "Add Stair Run"))
{
    trans.Start();

    XYZ startPoint = new XYZ(centerlineX, startY, level1.Elevation);
    XYZ endPoint = new XYZ(centerlineX, endY, level1.Elevation);
    Line locationPath = Line.CreateBound(startPoint, endPoint);

    var run = Autodesk.Revit.DB.Architecture.StairsRun.CreateStraightRun(
        doc, stairsId, locationPath,
        Autodesk.Revit.DB.Architecture.StairsRunJustification.Center
    );

    run.ActualRunWidth = stairWidth;

    trans.Commit();
}

stairEdit.Commit(new SimpleFailuresPreprocessor());
```

**Result:**
- Stair centerline: 860mm
- Stair edges (body): 360mm to 1360mm
- Stair edges (with stringers): 310mm to 1410mm
- Start Y: 1310mm
- End Y: 5630mm

## Example 2: Centered Stairs in Room

**Requirement:** Create stairs centered in a 10m × 10m room.

**Calculation:**

```csharp
// Room dimensions
double roomWidth = 10000.0 / 304.8; // Interior dimension
double roomDepth = 10000.0 / 304.8;

// Stair dimensions
double stairWidth = 1200.0 / 304.8; // Wider stair
double runLength = 5000.0 / 304.8;

// Center in room
double centerlineX = roomWidth / 2.0; // 5000mm
double centerlineY = roomDepth / 2.0; // 5000mm

// Start and end positions
double startY = centerlineY - (runLength / 2.0); // 2500mm
double endY = centerlineY + (runLength / 2.0); // 7500mm

// Create stairs at room center
StairsEditScope stairEdit = new StairsEditScope(doc, "Create Centered Stairs");
ElementId stairsId = stairEdit.Start(baseLevel.Id, topLevel.Id);

using (Transaction trans = new Transaction(doc, "Add Stair Run"))
{
    trans.Start();

    XYZ startPoint = new XYZ(centerlineX, startY, baseLevel.Elevation);
    XYZ endPoint = new XYZ(centerlineX, endY, baseLevel.Elevation);
    Line locationPath = Line.CreateBound(startPoint, endPoint);

    var run = Autodesk.Revit.DB.Architecture.StairsRun.CreateStraightRun(
        doc, stairsId, locationPath,
        Autodesk.Revit.DB.Architecture.StairsRunJustification.Center
    );

    run.ActualRunWidth = stairWidth;

    trans.Commit();
}

stairEdit.Commit(new SimpleFailuresPreprocessor());
```

## Example 3: Stairs with Specific Clearances

**Requirement:** Create stairs with 800mm clearance from front wall, 500mm from side wall.

```csharp
// Wall positions
double sideWallInterior = 310.0 / 304.8;
double frontWallInterior = 310.0 / 304.8;

// Clearances
double sideClearance = 500.0 / 304.8;
double frontClearance = 800.0 / 304.8;

// Stair dimensions
double stairWidth = 1000.0 / 304.8;
double runLength = 4500.0 / 304.8;

// Calculate position
double centerlineX = sideWallInterior + sideClearance + (stairWidth / 2.0);
double startY = frontWallInterior + frontClearance;
double endY = startY + runLength;

// Create stairs
// ... (same StairsEditScope pattern as above)
```

**Result:**
- Centerline X: 310mm + 500mm + 500mm = 1310mm
- Start Y: 310mm + 800mm = 1110mm
- End Y: 1110mm + 4500mm = 5610mm

## Example 4: Accounting for Stringer Width

**Problem:** Stairs are positioned, but stringers extend beyond desired boundaries.

**Solution:** Adjust centerline by half stringer width.

```csharp
// Without stringer consideration
double basicCenterline = wallFace + (stairWidth / 2.0); // 810mm

// With stringer consideration
double stringerWidth = 50.0 / 304.8;
double adjustedCenterline = basicCenterline + stringerWidth; // 860mm

// Result:
// Basic: stair body from 310mm to 1310mm, stringer extends to 260mm-1360mm
// Adjusted: stair body from 360mm to 1360mm, stringer extends to 310mm-1410mm
```

## Key Position Calculations

**Flush with wall (considering stringers):**
```
centerlineX = wallFace + (stairWidth / 2) + stringerWidth
```

**Centered in space:**
```
centerlineX = spaceWidth / 2
centerlineY = spaceDepth / 2
startY = centerlineY - (runLength / 2)
endY = centerlineY + (runLength / 2)
```

**With clearances:**
```
centerlineX = referenceFace + clearance + (stairWidth / 2)
startY = referenceFace + clearance
endY = startY + runLength
```

**Stair bounding box:**
```
minX = centerlineX - (stairWidth / 2)
maxX = centerlineX + (stairWidth / 2)
minY = startY
maxY = endY
```

## Verification After Creation

```csharp
// Get created stairs
var stairs = new FilteredElementCollector(doc)
    .OfCategory(BuiltInCategory.OST_Stairs)
    .WhereElementIsNotElementType()
    .FirstOrDefault();

BoundingBoxXYZ bbox = stairs.get_BoundingBox(null);

// Check actual position
double actualMinX = bbox.Min.X * 304.8;
double actualMaxX = bbox.Max.X * 304.8;
double actualMinY = bbox.Min.Y * 304.8;
double actualMaxY = bbox.Max.Y * 304.8;

double actualCenterX = (actualMinX + actualMaxX) / 2.0;
double actualWidth = actualMaxX - actualMinX;
double actualLength = actualMaxY - actualMinY;

return $"Actual position:\n" +
       $"Centerline X: {actualCenterX:F0}mm\n" +
       $"Width: {actualWidth:F0}mm (from {actualMinX:F0}mm to {actualMaxX:F0}mm)\n" +
       $"Length: {actualLength:F0}mm (from {actualMinY:F0}mm to {actualMaxY:F0}mm)";
```

## Best Practices

1. **Always account for stringers** when positioning near walls
2. **Verify with bounding box** after creation
3. **Use clearances** to ensure adequate space around stairs
4. **Consider stair direction** - runs from lower Y to higher Y typically
5. **Check wall interference** - ensure stairs don't intersect walls
