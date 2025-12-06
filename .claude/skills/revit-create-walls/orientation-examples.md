# Wall Orientation Examples

This document explains wall orientation logic and provides examples for ensuring walls face the correct direction.

## Understanding Wall Orientation

In Revit, walls have two faces:
- **Exterior face:** The "outside" or "positive" face
- **Interior face:** The "inside" or "negative" face

For multi-layer walls (like brick exterior walls), the layer order matters. The wall must be oriented so the exterior finish (brick) faces outward.

## Wall Normal Vector

The wall's orientation is determined by its **normal vector** - a perpendicular vector pointing from the wall's centerline toward the exterior face.

**Calculation:**
```csharp
// Get wall endpoints
LocationCurve locCurve = wall.Location as LocationCurve;
Line line = locCurve.Curve as Line;
XYZ start = line.GetEndPoint(0);
XYZ end = line.GetEndPoint(1);

// Calculate direction vector (along wall)
XYZ direction = (end - start).Normalize();

// Calculate normal vector (perpendicular to wall, pointing to exterior face)
XYZ normal = direction.CrossProduct(XYZ.BasisZ).Normalize();
```

## Orientation Logic by Wall Position

### South Wall (Bottom, along X-axis)
**Should face:** South (negative Y direction)
**Normal should be:** `normal.Y < 0`

```csharp
bool shouldPointSouth = normal.Y < 0;
if (!shouldPointSouth)
{
    wall.Flip();
}
```

### East Wall (Right, along Y-axis)
**Should face:** East (positive X direction)
**Normal should be:** `normal.X > 0`

```csharp
bool shouldPointEast = normal.X > 0;
if (!shouldPointEast)
{
    wall.Flip();
}
```

### North Wall (Top, along X-axis)
**Should face:** North (positive Y direction)
**Normal should be:** `normal.Y > 0`

```csharp
bool shouldPointNorth = normal.Y > 0;
if (!shouldPointNorth)
{
    wall.Flip();
}
```

### West Wall (Left, along Y-axis)
**Should face:** West (negative X direction)
**Normal should be:** `normal.X < 0`

```csharp
bool shouldPointWest = normal.X < 0;
if (!shouldPointWest)
{
    wall.Flip();
}
```

## Complete Example: Check and Fix All Wall Orientations

```csharp
using (Transaction trans = new Transaction(doc, "Fix Wall Orientations"))
{
    trans.Start();

    var walls = new FilteredElementCollector(doc)
        .OfCategory(BuiltInCategory.OST_Walls)
        .WhereElementIsNotElementType()
        .Cast<Wall>()
        .ToList();

    foreach (var wall in walls)
    {
        LocationCurve locCurve = wall.Location as LocationCurve;
        if (locCurve == null) continue;

        Line line = locCurve.Curve as Line;
        if (line == null) continue;

        XYZ start = line.GetEndPoint(0);
        XYZ end = line.GetEndPoint(1);
        XYZ midpoint = (start + end) / 2.0;

        // Calculate normal
        XYZ direction = (end - start).Normalize();
        XYZ normal = direction.CrossProduct(XYZ.BasisZ).Normalize();

        // Determine which wall this is based on position
        double midX = midpoint.X * 304.8; // Convert to mm
        double midY = midpoint.Y * 304.8;

        bool shouldFlip = false;

        // South wall (Y ≈ 155mm)
        if (Math.Abs(midY - 155.0) < 50.0)
        {
            shouldFlip = !(normal.Y < -0.5); // Should point south (negative Y)
        }
        // East wall (X ≈ 9845mm)
        else if (Math.Abs(midX - 9845.0) < 50.0)
        {
            shouldFlip = !(normal.X > 0.5); // Should point east (positive X)
        }
        // North wall (Y ≈ 9845mm)
        else if (Math.Abs(midY - 9845.0) < 50.0)
        {
            shouldFlip = !(normal.Y > 0.5); // Should point north (positive Y)
        }
        // West wall (X ≈ 155mm)
        else if (Math.Abs(midX - 155.0) < 50.0)
        {
            shouldFlip = !(normal.X < -0.5); // Should point west (negative X)
        }

        if (shouldFlip)
        {
            wall.Flip();
        }
    }

    trans.Commit();
}
```

## Verification

After flipping walls, verify orientations:

```csharp
// Query all walls and check their normals
var walls = new FilteredElementCollector(doc)
    .OfCategory(BuiltInCategory.OST_Walls)
    .WhereElementIsNotElementType()
    .Cast<Wall>()
    .ToList();

foreach (var wall in walls)
{
    LocationCurve locCurve = wall.Location as LocationCurve;
    Line line = locCurve.Curve as Line;
    XYZ start = line.GetEndPoint(0);
    XYZ end = line.GetEndPoint(1);
    XYZ direction = (end - start).Normalize();
    XYZ normal = direction.CrossProduct(XYZ.BasisZ).Normalize();

    // Log or return normal vector for verification
    // normal.X, normal.Y, normal.Z should match expected directions
}
```

## Common Patterns

### Pattern 1: Create and Immediately Orient
```csharp
Wall wall = Wall.Create(doc, wallLine, wallType.Id, level.Id, height, 0, false, false);

// Immediately check and fix orientation
XYZ direction = (end - start).Normalize();
XYZ normal = direction.CrossProduct(XYZ.BasisZ).Normalize();

if (/* normal not in desired direction */)
{
    wall.Flip();
}
```

### Pattern 2: Batch Orient All Walls
Create all walls first, then run a single orientation pass (shown in complete example above).

### Pattern 3: User-Selected Walls
```csharp
// Get selected wall IDs from mcp__revit__get_selected_elements
ElementId wallId = new ElementId(selectedId);
Wall wall = doc.GetElement(wallId) as Wall;

if (wall != null)
{
    wall.Flip();
}
```

## Key Takeaways

1. **Direction matters for multi-layer walls:** Brick, insulation, and other layers have a specific order.

2. **Always verify after creation:** Wall orientation may not be predictable from creation parameters alone.

3. **Use cross product for normal:** The cross product of direction × Z-axis gives the perpendicular vector.

4. **Threshold for direction checks:** Use threshold (e.g., `> 0.5` or `< -0.5`) instead of exact comparison to handle floating-point precision.

5. **Coordinate system:** Revit uses:
   - +X = East
   - +Y = North
   - +Z = Up
