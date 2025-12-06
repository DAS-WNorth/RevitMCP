# Stairs Troubleshooting Guide

This document provides detailed solutions to common stair creation issues.

## Issue 1: Stairs Not Persisting / Disappearing

**Symptoms:**
- Stairs appear to be created but don't exist after operation
- Query for stairs returns null or empty
- No error messages, but stairs missing

**Root Cause:**
StairsEditScope disposed without proper commit, causing automatic rollback.

**Solution:**
```csharp
// WRONG - stairs will disappear
StairsEditScope stairEdit = new StairsEditScope(doc, "Create Staircase");
// ... create stairs ...
// EditScope disposed without commit = automatic rollback

// CORRECT - stairs will persist
StairsEditScope stairEdit = new StairsEditScope(doc, "Create Staircase");
// ... create stairs ...
stairEdit.Commit(new SimpleFailuresPreprocessor());
```

**Verification:**
```csharp
var stairs = new FilteredElementCollector(doc)
    .OfCategory(BuiltInCategory.OST_Stairs)
    .WhereElementIsNotElementType()
    .Count();

return $"Number of stairs in model: {stairs}";
```

## Issue 2: SimpleFailuresPreprocessor Not Found (CS0246)

**Symptoms:**
- Compilation error: CS0246
- Message: Type or namespace 'SimpleFailuresPreprocessor' could not be found

**Root Cause:**
Either SimpleFailuresPreprocessor class doesn't exist, or CodeExecutor doesn't reference RevitBridge assembly.

**Solution Steps:**

**Step 1:** Verify SimpleFailuresPreprocessor.cs exists
- Location: `RevitBridge/SimpleFailuresPreprocessor.cs`
- Content:
```csharp
using Autodesk.Revit.DB;

namespace RevitBridge
{
    public class SimpleFailuresPreprocessor : IFailuresPreprocessor
    {
        public FailureProcessingResult PreprocessFailures(FailuresAccessor failuresAccessor)
        {
            return FailureProcessingResult.Continue;
        }
    }
}
```

**Step 2:** Verify RevitBridge.csproj includes the file
```xml
<Compile Include="SimpleFailuresPreprocessor.cs" />
```

**Step 3:** Verify CodeExecutor.cs references RevitBridge
- Around line 87, add:
```csharp
MetadataReference.CreateFromFile(typeof(App).Assembly.Location)
```

**Step 4:** Verify CodeExecutor adds using statement
- Around line 61, wrapped code should include:
```csharp
using RevitBridge;
```

**Step 5:** Rebuild RevitBridge
```bash
msbuild RevitBridge.csproj /property:Configuration=R2025 -restore
```

## Issue 3: Stairs Not Reaching Top Level

**Symptoms:**
- Warning about stairs not reaching target elevation
- Stairs stop short of top level
- Gap at top of stairs

**Root Cause:**
Insufficient run length for the required rise.

**Diagnosis:**
```csharp
var stairs = new FilteredElementCollector(doc)
    .OfCategory(BuiltInCategory.OST_Stairs)
    .WhereElementIsNotElementType()
    .FirstOrDefault();

BoundingBoxXYZ bbox = stairs.get_BoundingBox(null);

double actualTop = bbox.Max.Z;
double targetTop = topLevel.Elevation;
double shortage = (targetTop - actualTop) * 304.8;

return $"Stairs reach {actualTop*304.8:F0}mm, target {targetTop*304.8:F0}mm, short by {shortage:F0}mm";
```

**Solution:**
Increase run length to allow stairs to reach target elevation.

```csharp
// Calculate required run based on rise
double totalRise = topLevel.Elevation - baseLevel.Elevation;
double risePerTread = 7.0 / 12.0; // 7 inches
double treadDepth = 11.0 / 12.0; // 11 inches

int numRisers = (int)Math.Ceiling(totalRise / risePerTread);
int numTreads = numRisers - 1;
double requiredRun = numTreads * treadDepth;

// Add margin
double runLength = requiredRun + 0.5; // Add 6 inches margin

// Use this run length when creating stairs
```

## Issue 4: Floor Opening Has Gap from Stairs

**Symptoms:**
- Gap between floor opening edge and stair edge
- Opening too wide or too narrow
- Opening doesn't align with stair top

**Root Cause:**
Opening dimensions don't match stair bounding box exactly.

**Diagnosis:**
```csharp
var stairs = // ... get stairs
var opening = // ... get opening

BoundingBoxXYZ stairBbox = stairs.get_BoundingBox(null);
BoundingBoxXYZ openingBbox = opening.get_BoundingBox(null);

double xGapMin = (openingBbox.Min.X - stairBbox.Min.X) * 304.8;
double xGapMax = (stairBbox.Max.X - openingBbox.Max.X) * 304.8;
double yGapMax = (stairBbox.Max.Y - openingBbox.Max.Y) * 304.8;

return $"Gaps: X min={xGapMin:F0}mm, X max={xGapMax:F0}mm, Y max={yGapMax:F0}mm";
```

**Solution:**
Match opening to stair bounding box exactly:

```csharp
// WRONG - adds extra width
double openingMaxX = stairBbox.Max.X + stringerWidth;

// CORRECT - matches exactly
double openingMinX = stairBbox.Min.X;
double openingMaxX = stairBbox.Max.X;
double openingMaxY = stairBbox.Max.Y; // Flush with stair top
```

## Issue 5: Transaction Failure

**Symptoms:**
- Error during transaction commit
- Transaction rolled back
- Stairs not created

**Diagnosis:**
Check error message for specific failure reason.

**Common Causes:**

**Cause 1:** Invalid level IDs
```csharp
// Verify levels exist
if (baseLevel == null || topLevel == null)
{
    return "Error: Levels not found";
}
```

**Cause 2:** Invalid geometry
```csharp
// Ensure start != end
if (startPoint.IsAlmostEqualTo(endPoint))
{
    return "Error: Start and end points are the same";
}
```

**Cause 3:** Location path not horizontal
```csharp
// Start and end must have same Z
XYZ startPoint = new XYZ(centerlineX, startY, baseLevel.Elevation);
XYZ endPoint = new XYZ(centerlineX, endY, baseLevel.Elevation); // Same Z!
```

## Issue 6: Stairs Wrong Width

**Symptoms:**
- Stairs narrower or wider than expected
- Stair bounding box doesn't match specified width

**Root Cause:**
`ActualRunWidth` not set or set incorrectly.

**Solution:**
```csharp
var run = Autodesk.Revit.DB.Architecture.StairsRun.CreateStraightRun(
    doc, stairsId, locationPath,
    Autodesk.Revit.DB.Architecture.StairsRunJustification.Center
);

// IMPORTANT: Set width
run.ActualRunWidth = stairWidth; // In feet

// Verify
double actualWidth = run.ActualRunWidth * 304.8;
return $"Stair width set to {actualWidth:F0}mm";
```

## Issue 7: Location Path Error

**Symptoms:**
- Error creating stairs run
- Invalid curve error

**Root Cause:**
Location path invalid (wrong Z coordinate, zero length, or not a line).

**Solution:**
```csharp
// Must be horizontal line at base level
XYZ startPoint = new XYZ(centerlineX, startY, baseLevel.Elevation);
XYZ endPoint = new XYZ(centerlineX, endY, baseLevel.Elevation);

// Verify
if (Math.Abs(startPoint.Z - endPoint.Z) > 0.001)
{
    return "Error: Start and end must have same Z coordinate";
}

double length = startPoint.DistanceTo(endPoint);
if (length < 0.1)
{
    return "Error: Location path too short";
}

Line locationPath = Line.CreateBound(startPoint, endPoint);
```

## Issue 8: Stairs Intersecting Walls

**Symptoms:**
- Stairs overlap with walls
- Clash warnings

**Diagnosis:**
Check stair bounding box vs wall positions.

**Solution:**
Adjust stair position to account for wall thickness and clearances:

```csharp
// Calculate position with proper clearances
double wallInteriorFace = 310.0 / 304.8;
double minimumClearance = 100.0 / 304.8; // 100mm minimum
double stairWidth = 1000.0 / 304.8;

double centerlineX = wallInteriorFace + minimumClearance + (stairWidth / 2.0);

// Verify no intersection
BoundingBoxXYZ stairBbox = stairs.get_BoundingBox(null);
if (stairBbox.Min.X < wallInteriorFace)
{
    return "Warning: Stairs intersect wall";
}
```

## Diagnostic Pattern

When troubleshooting any stair issue, use this comprehensive diagnostic:

```csharp
// Query stairs
var stairs = new FilteredElementCollector(doc)
    .OfCategory(BuiltInCategory.OST_Stairs)
    .WhereElementIsNotElementType()
    .ToList();

if (stairs.Count == 0)
{
    return "ERROR: No stairs found in model";
}

var stair = stairs[0];
BoundingBoxXYZ bbox = stair.get_BoundingBox(null);

// Get levels
var levels = new FilteredElementCollector(doc)
    .OfClass(typeof(Level))
    .Cast<Level>()
    .OrderBy(l => l.Elevation)
    .ToList();

// Build diagnostic report
List<string> diagnostics = new List<string>();
diagnostics.Add($"Stairs found: {stairs.Count}");
diagnostics.Add($"Bounding box:");
diagnostics.Add($"  Min: ({bbox.Min.X*304.8:F0}, {bbox.Min.Y*304.8:F0}, {bbox.Min.Z*304.8:F0})mm");
diagnostics.Add($"  Max: ({bbox.Max.X*304.8:F0}, {bbox.Max.Y*304.8:F0}, {bbox.Max.Z*304.8:F0})mm");
diagnostics.Add($"Dimensions:");
diagnostics.Add($"  Width: {(bbox.Max.X-bbox.Min.X)*304.8:F0}mm");
diagnostics.Add($"  Length: {(bbox.Max.Y-bbox.Min.Y)*304.8:F0}mm");
diagnostics.Add($"  Rise: {(bbox.Max.Z-bbox.Min.Z)*304.8:F0}mm");
diagnostics.Add($"Rise rate: {(bbox.Max.Z-bbox.Min.Z)/(bbox.Max.Y-bbox.Min.Y):F3}");

if (levels.Count >= 2)
{
    diagnostics.Add($"Level 1 elevation: {levels[0].Elevation*304.8:F0}mm");
    diagnostics.Add($"Level 2 elevation: {levels[1].Elevation*304.8:F0}mm");
    diagnostics.Add($"Stairs top elevation: {bbox.Max.Z*304.8:F0}mm");
    diagnostics.Add($"Gap to level: {(levels[1].Elevation-bbox.Max.Z)*304.8:F0}mm");
}

return string.Join("\n", diagnostics);
```

## Key Debugging Steps

1. **Verify stairs exist:** Query BuiltInCategory.OST_Stairs
2. **Check bounding box:** Confirms actual dimensions and position
3. **Verify StairsEditScope commit:** Ensure SimpleFailuresPreprocessor used
4. **Check level alignment:** Compare stair top to target level
5. **Inspect run length:** Calculate if sufficient for rise
6. **Review error messages:** Read transaction failure details
7. **Test in isolation:** Create minimal test case

## Prevention Checklist

Before creating stairs:
- [ ] Levels verified to exist
- [ ] StairsEditScope will be committed with SimpleFailuresPreprocessor
- [ ] Run length calculated for required rise
- [ ] Position calculated with clearances
- [ ] Location path is horizontal (same Z)
- [ ] Width specified in feet
- [ ] CodeExecutor references RevitBridge assembly
