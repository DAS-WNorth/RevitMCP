# Wall Positioning Examples

This document provides detailed examples of wall positioning calculations for common scenarios.

## Example 1: 10m × 10m Building with 310mm External Walls

**Requirement:** Create a square building where exterior wall faces are at exactly 0mm and 10000mm.

**Wall Specification:**
- Wall type: "Wall-Ext_102Bwk-50Air-45Ins-100DBlk-12P"
- Wall width: 310mm (1.017 feet)
- Building dimensions: 10m × 10m (exterior faces)

**Calculation:**

For walls positioned by centerline:
- Half wall width: 310mm / 2 = 155mm (0.508 feet)
- Inner wall centerline: 0mm + 155mm = 155mm
- Outer wall centerline: 10000mm - 155mm = 9845mm

**Code:**

```csharp
// Unit conversion
double wallWidth = 310.0 / 304.8; // feet
double halfWall = wallWidth / 2.0;

// Wall positions (in feet)
double innerOffset = 155.0 / 304.8;  // 0.508 feet
double outerOffset = 9845.0 / 304.8; // 32.300 feet

// Create south wall (along X axis, at Y = innerOffset)
XYZ southStart = new XYZ(innerOffset, innerOffset, 0);
XYZ southEnd = new XYZ(outerOffset, innerOffset, 0);
Line southLine = Line.CreateBound(southStart, southEnd);
Wall southWall = Wall.Create(doc, southLine, wallType.Id, baseLevel.Id, height, 0, false, false);

// Create east wall (along Y axis, at X = outerOffset)
XYZ eastStart = new XYZ(outerOffset, innerOffset, 0);
XYZ eastEnd = new XYZ(outerOffset, outerOffset, 0);
Line eastLine = Line.CreateBound(eastStart, eastEnd);
Wall eastWall = Wall.Create(doc, eastLine, wallType.Id, baseLevel.Id, height, 0, false, false);

// Create north wall (along X axis, at Y = outerOffset)
XYZ northStart = new XYZ(outerOffset, outerOffset, 0);
XYZ northEnd = new XYZ(innerOffset, outerOffset, 0);
Line northLine = Line.CreateBound(northStart, northEnd);
Wall northWall = Wall.Create(doc, northLine, wallType.Id, baseLevel.Id, height, 0, false, false);

// Create west wall (along Y axis, at X = innerOffset)
XYZ westStart = new XYZ(innerOffset, outerOffset, 0);
XYZ westEnd = new XYZ(innerOffset, innerOffset, 0);
Line westLine = Line.CreateBound(westStart, westEnd);
Wall westWall = Wall.Create(doc, westLine, wallType.Id, baseLevel.Id, height, 0, false, false);
```

**Result:**
- Interior space: 9690mm × 9690mm (10000mm - 2×155mm)
- Exterior dimensions: 10000mm × 10000mm (exact)

## Example 2: Interior Wall Centered in Space

**Requirement:** Create an interior partition wall centered at X = 5000mm, spanning from Y = 1000mm to Y = 9000mm.

**Wall Specification:**
- Wall type: Interior partition (100mm thick)
- Position: Centerline at 5000mm

**Code:**

```csharp
double wallCenterline = 5000.0 / 304.8; // feet
double startY = 1000.0 / 304.8;
double endY = 9000.0 / 304.8;

XYZ start = new XYZ(wallCenterline, startY, 0);
XYZ end = new XYZ(wallCenterline, endY, 0);
Line wallLine = Line.CreateBound(start, end);

Wall wall = Wall.Create(doc, wallLine, wallType.Id, baseLevel.Id, height, 0, false, false);
```

## Example 3: Wall Flush with Interior Face

**Requirement:** Create a wall where the interior face is at exactly X = 1000mm.

**Wall Specification:**
- Wall width: 200mm
- Interior face position: 1000mm

**Calculation:**
- Interior face: 1000mm
- Wall centerline: 1000mm + (200mm / 2) = 1100mm

**Code:**

```csharp
double wallWidth = 200.0 / 304.8;
double interiorFace = 1000.0 / 304.8;
double wallCenterline = interiorFace + (wallWidth / 2.0);

XYZ start = new XYZ(wallCenterline, startY, 0);
XYZ end = new XYZ(wallCenterline, endY, 0);
Line wallLine = Line.CreateBound(start, end);

Wall wall = Wall.Create(doc, wallLine, wallType.Id, baseLevel.Id, height, 0, false, false);
```

## Key Takeaways

1. **Always determine reference point:** Is the specified dimension for centerline, interior face, or exterior face?

2. **Calculate offset from centerline:**
   - Exterior face → Centerline: add half wall width
   - Interior face → Centerline: subtract half wall width
   - Centerline → no offset needed

3. **Account for corners:** When walls meet at corners, their centerlines are typically at half-width offset from the desired boundary.

4. **Verify with bounding box:** After creation, check wall bounding boxes to confirm actual positions.

5. **Unit consistency:** Always convert to feet before passing to Revit API.
