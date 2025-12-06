---
name: revit-create-walls
description: Create walls in Revit using the RevitMCP API. Use this skill when the user asks to create walls, build walls, add walls, or construct walls in a Revit model. Handles wall positioning, orientation, dimensions, and ensuring proper facing direction for multi-layer walls.
---

# Revit Wall Creation Skill

This skill provides step-by-step guidance for creating walls in Revit using the RevitMCP execute_code tool.

## When to Use This Skill

Use this skill when:
- User asks to create, build, or add walls to a Revit model
- User specifies wall dimensions, positions, or layouts
- User mentions creating enclosures, rooms, or building perimeters
- User needs walls with specific orientations or material facings

## Prerequisites

Before creating walls, ensure:
1. RevitBridge is connected and running
2. You understand the required wall dimensions and positions
3. You know which levels the walls should be associated with

## Step-by-Step Instructions

### 1. Gather Requirements

Ask yourself or the user:
- What are the wall dimensions (length, height)?
- Where should the walls be positioned (coordinates)?
- Which level should the walls be based on?
- Should walls be positioned by centerline, interior face, or exterior face?
- For multi-layer walls, which face should be outward?

### 2. Get Available Levels

Always start by querying available levels:

```csharp
var levels = new FilteredElementCollector(doc)
    .OfClass(typeof(Level))
    .Cast<Level>()
    .OrderBy(l => l.Elevation)
    .ToList();

// Get the base level
var baseLevel = levels[0]; // or select appropriate level
```

### 3. Find Wall Type

Query available wall types to find the appropriate one:

```csharp
var wallType = new FilteredElementCollector(doc)
    .OfClass(typeof(WallType))
    .Cast<WallType>()
    .FirstOrDefault(wt => wt.Name.Contains("desired-wall-type-name"));
```

Common wall types in this project:
- "Wall-Ext_102Bwk-50Air-45Ins-100DBlk-12P" (310mm external wall with brick)

### 4. Calculate Wall Positioning

**CRITICAL:** For multi-layer walls, consider which face should be at the specified position.

**Example:** For 10m × 10m building with 310mm thick external walls:
- If exterior faces should be at 0mm and 10000mm boundaries:
  - Wall centerline positions: 155mm and 9845mm (half thickness from boundary)
  - Calculate: centerline = boundary ± (wallWidth / 2)

See `positioning-examples.md` for detailed positioning calculations.

### 5. Create Walls with Proper Orientation

Use `Wall.Create()` to create walls:

```csharp
using (Transaction trans = new Transaction(doc, "Create Walls"))
{
    trans.Start();

    // Define wall start and end points
    XYZ start = new XYZ(x1, y1, 0);
    XYZ end = new XYZ(x2, y2, 0);
    Line wallLine = Line.CreateBound(start, end);

    // Create wall
    Wall wall = Wall.Create(doc, wallLine, wallType.Id, baseLevel.Id, height, 0, false, false);

    trans.Commit();
}
```

### 6. Check and Correct Wall Orientation

**CRITICAL:** For multi-layer walls (like brick exterior), ensure the correct face points outward.

After creating walls, check orientation:

```csharp
LocationCurve locCurve = wall.Location as LocationCurve;
Line line = locCurve.Curve as Line;
XYZ start = line.GetEndPoint(0);
XYZ end = line.GetEndPoint(1);

// Calculate wall normal (perpendicular direction)
XYZ direction = (end - start).Normalize();
XYZ normal = direction.CrossProduct(XYZ.BasisZ).Normalize();

// Check if normal points in desired direction
// For example, south wall should have normal.Y < 0 (pointing south)
// If wrong, flip the wall:
wall.Flip();
```

See `orientation-examples.md` for detailed orientation logic for each wall direction.

### 7. Verify Results

After creating walls:
1. Query walls to confirm they were created
2. Check wall orientations are correct
3. Verify dimensions and positions
4. Take screenshot if needed for user confirmation

## Important Best Practices

1. **Unit Conversion:** Revit uses feet internally. Convert millimeters:
   ```csharp
   double valueInFeet = millimeters / 304.8;
   ```

2. **Wall Thickness:** Always account for wall thickness when positioning by exterior/interior faces

3. **Orientation Matters:** Multi-layer walls have inside/outside faces - always verify after creation

4. **Transaction Safety:** Always wrap creation in transactions with proper error handling

5. **Level Association:** Walls must be associated with a valid level

## Reference Files

- `positioning-examples.md` - Detailed wall positioning calculations
- `orientation-examples.md` - Wall orientation logic and flip conditions
- `common-patterns.md` - Frequently used wall creation patterns

## Common Issues and Solutions

**Issue:** Wall facing wrong direction (brick inside instead of outside)
**Solution:** Use wall.Flip() to reverse the wall orientation

**Issue:** Walls not at exact dimensions
**Solution:** Calculate centerline position accounting for wall thickness

**Issue:** Wall height not as expected
**Solution:** Ensure height parameter is in feet, not millimeters

## Example Usage

For complete working examples, see `positioning-examples.md` and `orientation-examples.md`.
