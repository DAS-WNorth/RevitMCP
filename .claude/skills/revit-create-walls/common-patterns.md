# Common Wall Creation Patterns

This document provides complete, copy-paste-ready code patterns for common wall creation scenarios.

## Pattern 1: Create Single Wall

```csharp
// Get level
var levels = new FilteredElementCollector(doc)
    .OfClass(typeof(Level))
    .Cast<Level>()
    .OrderBy(l => l.Elevation)
    .FirstOrDefault();

// Get wall type
var wallType = new FilteredElementCollector(doc)
    .OfClass(typeof(WallType))
    .Cast<WallType>()
    .FirstOrDefault(wt => wt.Name.Contains("Wall-Ext"));

// Define wall geometry
double startX = 1000.0 / 304.8; // Convert mm to feet
double startY = 1000.0 / 304.8;
double endX = 5000.0 / 304.8;
double endY = 1000.0 / 304.8;
double height = 3000.0 / 304.8;

using (Transaction trans = new Transaction(doc, "Create Wall"))
{
    trans.Start();

    XYZ start = new XYZ(startX, startY, 0);
    XYZ end = new XYZ(endX, endY, 0);
    Line wallLine = Line.CreateBound(start, end);

    Wall wall = Wall.Create(doc, wallLine, wallType.Id, levels.Id, height, 0, false, false);

    trans.Commit();
}

return "Wall created successfully";
```

## Pattern 2: Create Rectangular Room (4 Walls)

```csharp
// Get level and wall type
var level = new FilteredElementCollector(doc)
    .OfClass(typeof(Level))
    .Cast<Level>()
    .OrderBy(l => l.Elevation)
    .FirstOrDefault();

var wallType = new FilteredElementCollector(doc)
    .OfClass(typeof(WallType))
    .Cast<WallType>()
    .FirstOrDefault(wt => wt.Name.Contains("Wall-Ext"));

// Define room dimensions (in mm, convert to feet)
double wallThickness = 310.0 / 304.8;
double halfWall = wallThickness / 2.0;
double roomWidth = 10000.0 / 304.8;
double roomDepth = 10000.0 / 304.8;
double wallHeight = 3000.0 / 304.8;

// Calculate wall centerlines for exterior faces at 0 and room dimension
double innerOffset = halfWall;
double outerOffsetX = roomWidth - halfWall;
double outerOffsetY = roomDepth - halfWall;

using (Transaction trans = new Transaction(doc, "Create Room Walls"))
{
    trans.Start();

    // South wall (bottom, along X)
    XYZ southStart = new XYZ(innerOffset, innerOffset, 0);
    XYZ southEnd = new XYZ(outerOffsetX, innerOffset, 0);
    Line southLine = Line.CreateBound(southStart, southEnd);
    Wall southWall = Wall.Create(doc, southLine, wallType.Id, level.Id, wallHeight, 0, false, false);

    // East wall (right, along Y)
    XYZ eastStart = new XYZ(outerOffsetX, innerOffset, 0);
    XYZ eastEnd = new XYZ(outerOffsetX, outerOffsetY, 0);
    Line eastLine = Line.CreateBound(eastStart, eastEnd);
    Wall eastWall = Wall.Create(doc, eastLine, wallType.Id, level.Id, wallHeight, 0, false, false);

    // North wall (top, along X)
    XYZ northStart = new XYZ(outerOffsetX, outerOffsetY, 0);
    XYZ northEnd = new XYZ(innerOffset, outerOffsetY, 0);
    Line northLine = Line.CreateBound(northStart, northEnd);
    Wall northWall = Wall.Create(doc, northLine, wallType.Id, level.Id, wallHeight, 0, false, false);

    // West wall (left, along Y)
    XYZ westStart = new XYZ(innerOffset, outerOffsetY, 0);
    XYZ westEnd = new XYZ(innerOffset, innerOffset, 0);
    Line westLine = Line.CreateBound(westStart, westEnd);
    Wall westWall = Wall.Create(doc, westLine, wallType.Id, level.Id, wallHeight, 0, false, false);

    trans.Commit();
}

return "4 walls created successfully";
```

## Pattern 3: Create Walls on Multiple Levels

```csharp
// Get levels
var levels = new FilteredElementCollector(doc)
    .OfClass(typeof(Level))
    .Cast<Level>()
    .OrderBy(l => l.Elevation)
    .ToList();

var level1 = levels[0];
var level2 = levels[1];

// Get wall type
var wallType = new FilteredElementCollector(doc)
    .OfClass(typeof(WallType))
    .Cast<WallType>()
    .FirstOrDefault(wt => wt.Name.Contains("Wall-Ext"));

// Wall dimensions
double wallThickness = 310.0 / 304.8;
double halfWall = wallThickness / 2.0;
double buildingSize = 10000.0 / 304.8;
double wallHeight = 3000.0 / 304.8;

double innerOffset = halfWall;
double outerOffset = buildingSize - halfWall;

using (Transaction trans = new Transaction(doc, "Create Multi-Level Walls"))
{
    trans.Start();

    // Create walls on level 1
    var level1Walls = CreateWallsForLevel(doc, wallType, level1, innerOffset, outerOffset, wallHeight);

    // Create walls on level 2
    var level2Walls = CreateWallsForLevel(doc, wallType, level2, innerOffset, outerOffset, wallHeight);

    trans.Commit();
}

return $"Created {4} walls on level 1 and {4} walls on level 2";

// Helper method
List<Wall> CreateWallsForLevel(Document doc, WallType wallType, Level level,
                                double innerOffset, double outerOffset, double height)
{
    List<Wall> walls = new List<Wall>();

    // South wall
    walls.Add(Wall.Create(doc,
        Line.CreateBound(new XYZ(innerOffset, innerOffset, 0), new XYZ(outerOffset, innerOffset, 0)),
        wallType.Id, level.Id, height, 0, false, false));

    // East wall
    walls.Add(Wall.Create(doc,
        Line.CreateBound(new XYZ(outerOffset, innerOffset, 0), new XYZ(outerOffset, outerOffset, 0)),
        wallType.Id, level.Id, height, 0, false, false));

    // North wall
    walls.Add(Wall.Create(doc,
        Line.CreateBound(new XYZ(outerOffset, outerOffset, 0), new XYZ(innerOffset, outerOffset, 0)),
        wallType.Id, level.Id, height, 0, false, false));

    // West wall
    walls.Add(Wall.Create(doc,
        Line.CreateBound(new XYZ(innerOffset, outerOffset, 0), new XYZ(innerOffset, innerOffset, 0)),
        wallType.Id, level.Id, height, 0, false, false));

    return walls;
}
```

## Pattern 4: Create Wall and Fix Orientation in One Transaction

```csharp
using (Transaction trans = new Transaction(doc, "Create and Orient Wall"))
{
    trans.Start();

    // Create wall
    XYZ start = new XYZ(startX, startY, 0);
    XYZ end = new XYZ(endX, endY, 0);
    Line wallLine = Line.CreateBound(start, end);
    Wall wall = Wall.Create(doc, wallLine, wallType.Id, level.Id, height, 0, false, false);

    // Check orientation
    LocationCurve locCurve = wall.Location as LocationCurve;
    Line line = locCurve.Curve as Line;
    XYZ lineStart = line.GetEndPoint(0);
    XYZ lineEnd = line.GetEndPoint(1);
    XYZ direction = (lineEnd - lineStart).Normalize();
    XYZ normal = direction.CrossProduct(XYZ.BasisZ).Normalize();

    // Flip if needed (example: south wall should have normal.Y < 0)
    if (normal.Y > 0) // Wrong direction for south wall
    {
        wall.Flip();
    }

    trans.Commit();
}

return "Wall created and oriented correctly";
```

## Pattern 5: Query and Report Wall Properties

```csharp
var walls = new FilteredElementCollector(doc)
    .OfCategory(BuiltInCategory.OST_Walls)
    .WhereElementIsNotElementType()
    .Cast<Wall>()
    .ToList();

List<string> wallInfo = new List<string>();

foreach (var wall in walls)
{
    LocationCurve locCurve = wall.Location as LocationCurve;
    if (locCurve == null) continue;

    Line line = locCurve.Curve as Line;
    if (line == null) continue;

    // Get basic info
    string wallName = wall.Name;
    Level baseLevel = doc.GetElement(wall.LevelId) as Level;
    string levelName = baseLevel != null ? baseLevel.Name : "Unknown";

    // Get length
    double lengthFeet = line.Length;
    double lengthMm = lengthFeet * 304.8;

    // Get position
    XYZ start = line.GetEndPoint(0);
    XYZ end = line.GetEndPoint(1);
    XYZ midpoint = (start + end) / 2.0;

    // Get orientation
    XYZ direction = (end - start).Normalize();
    XYZ normal = direction.CrossProduct(XYZ.BasisZ).Normalize();

    wallInfo.Add($"{wallName} on {levelName}: " +
                 $"Length={lengthMm:F0}mm, " +
                 $"Center=({midpoint.X*304.8:F0}, {midpoint.Y*304.8:F0}), " +
                 $"Normal=({normal.X:F2}, {normal.Y:F2})");
}

return string.Join("\n", wallInfo);
```

## Pattern 6: Delete and Recreate Walls

```csharp
// Delete existing walls
var existingWalls = new FilteredElementCollector(doc)
    .OfCategory(BuiltInCategory.OST_Walls)
    .WhereElementIsNotElementType()
    .ToList();

using (Transaction trans = new Transaction(doc, "Delete Old Walls"))
{
    trans.Start();

    foreach (var wall in existingWalls)
    {
        doc.Delete(wall.Id);
    }

    trans.Commit();
}

// Recreate walls with new parameters
using (Transaction trans = new Transaction(doc, "Create New Walls"))
{
    trans.Start();

    // ... create walls as needed ...

    trans.Commit();
}

return "Walls recreated successfully";
```

## Key Takeaways

1. **Always use transactions** for any modification operations
2. **Convert units** from millimeters to feet before passing to Revit API
3. **Check wall orientation** after creation for multi-layer walls
4. **Use helpers** to avoid code duplication when creating similar walls
5. **Query before modifying** to understand existing elements
