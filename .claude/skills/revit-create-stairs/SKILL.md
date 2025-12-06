---
name: revit-create-stairs
description: Create stairs in Revit using the RevitMCP API. Use this skill when the user asks to create stairs, add a staircase, build stairs, or create vertical circulation. Handles stair positioning, dimensions, levels, floor openings, and proper StairsEditScope usage with SimpleFailuresPreprocessor.
---

# Revit Stairs Creation Skill

This skill provides comprehensive guidance for creating stairs in Revit using the RevitMCP execute_code tool.

## When to Use This Skill

Use this skill when:
- User asks to create, build, or add stairs to a Revit model
- User specifies stair dimensions, positions, or levels
- User mentions creating vertical circulation or access between floors
- User needs floor openings for stairs with headroom clearance

## Prerequisites

Before creating stairs, ensure:
1. RevitBridge is connected and running
2. SimpleFailuresPreprocessor class exists in RevitBridge
3. You understand the required levels and stair height
4. You know the stair position and dimensions
5. CodeExecutor has RevitBridge assembly reference

## Critical Requirements

**IMPORTANT:** Stairs require special handling in Revit:

1. **StairsEditScope:** Stairs must be created within a StairsEditScope, which is a transaction group wrapper
2. **SimpleFailuresPreprocessor:** The EditScope must be committed with an IFailuresPreprocessor to prevent automatic rollback
3. **RevitBridge reference:** CodeExecutor must reference the RevitBridge assembly to access SimpleFailuresPreprocessor

See `stairedit-scope-pattern.md` for detailed information.

## Step-by-Step Instructions

### 1. Verify Prerequisites

Before attempting to create stairs, verify:

```csharp
// SimpleFailuresPreprocessor should exist in RevitBridge assembly
// CodeExecutor should have this reference added:
// MetadataReference.CreateFromFile(typeof(App).Assembly.Location)
```

### 2. Get Levels

Stairs connect two levels:

```csharp
var levels = new FilteredElementCollector(doc)
    .OfClass(typeof(Level))
    .Cast<Level>()
    .OrderBy(l => l.Elevation)
    .ToList();

var baseLevel = levels[0];
var topLevel = levels[1]; // or appropriate top level
```

### 3. Calculate Stair Dimensions

Consider:
- **Stair width:** Typically 1000mm (3.28 feet)
- **Run length:** Must be sufficient for the rise height
- **Rise rate:** Typically 7" rise per 11" tread
- **Stringer width:** Account for stringer thickness (typically 50mm)

See `stair-calculations.md` for detailed calculations.

### 4. Position Stairs

Determine stair position considering:
- Wall clearances
- Stringer width offset from walls
- Center point vs edge positioning

Example: Stairs flush with west wall, 1m from front wall:
- Wall interior face: 310mm
- Stair width: 1000mm
- Stringer width: 50mm
- Stair centerline: 310mm + 500mm + 50mm = 860mm

See `positioning-examples.md` for complete examples.

### 5. Create Stairs Using StairsEditScope

**CRITICAL PATTERN:**

```csharp
StairsEditScope stairEdit = new StairsEditScope(doc, "Create Staircase");
ElementId stairsId = stairEdit.Start(baseLevel.Id, topLevel.Id);

using (Transaction trans = new Transaction(doc, "Add Stair Run"))
{
    trans.Start();

    // Create location path (horizontal line at base level)
    XYZ startPoint = new XYZ(centerlineX, startY, baseLevel.Elevation);
    XYZ endPoint = new XYZ(centerlineX, endY, baseLevel.Elevation);
    Line locationPath = Line.CreateBound(startPoint, endPoint);

    // Create straight run
    var run = Autodesk.Revit.DB.Architecture.StairsRun.CreateStraightRun(
        doc, stairsId, locationPath,
        Autodesk.Revit.DB.Architecture.StairsRunJustification.Center
    );

    run.ActualRunWidth = stairWidth;

    trans.Commit();
}

// CRITICAL: Commit with SimpleFailuresPreprocessor
stairEdit.Commit(new SimpleFailuresPreprocessor());
```

**Without the SimpleFailuresPreprocessor, stairs will not persist!**

### 6. Create Floor Opening (Optional)

If stairs pass through a floor, create an opening with proper headroom:

```csharp
// Get stair bounding box
BoundingBoxXYZ stairBbox = stairs.get_BoundingBox(null);

// Calculate headroom clearance (1.8m typical)
double headroomClearance = 1.8 * 3.28084; // Convert to feet
double criticalElevation = floorElevation - headroomClearance;

// Calculate where stairs reach critical elevation
double stairRise = stairBbox.Max.Z - stairBbox.Min.Z;
double stairRun = stairBbox.Max.Y - stairBbox.Min.Y;
double riseRate = stairRise / stairRun;

double elevationDiff = criticalElevation - baseLevel.Elevation;
double criticalRunDistance = elevationDiff / riseRate;
double openingStartY = stairBbox.Min.Y + criticalRunDistance;

// Create opening matching stair width exactly
double openingMinX = stairBbox.Min.X;
double openingMaxX = stairBbox.Max.X;
double openingMinY = openingStartY;
double openingMaxY = stairBbox.Max.Y;

// Create opening profile and opening
CurveArray openingProfile = new CurveArray();
// ... (add profile curves)
doc.Create.NewOpening(floor, openingProfile, true);
```

See `floor-openings.md` for complete examples.

### 7. Verify Results

After creating stairs:
1. Query stairs to confirm creation
2. Check stair bounding box for actual dimensions
3. Verify stairs reach the top level
4. Check floor opening alignment if created
5. Take screenshot for user confirmation

## Common Issues and Solutions

### Issue 1: Stairs Not Persisting
**Symptom:** Stairs created but disappear after operation
**Cause:** StairsEditScope disposed without proper commit
**Solution:** Use `stairEdit.Commit(new SimpleFailuresPreprocessor())`

### Issue 2: SimpleFailuresPreprocessor Not Found
**Symptom:** Compilation error CS0246
**Cause:** RevitBridge assembly not referenced in CodeExecutor
**Solution:** Ensure CodeExecutor.cs includes RevitBridge reference

### Issue 3: Stairs Not Reaching Top Level
**Symptom:** Warning about stairs not reaching elevation
**Cause:** Insufficient run length for the rise height
**Solution:** Increase run length based on rise rate calculation

### Issue 4: Floor Opening Too Wide/Narrow
**Symptom:** Gap between stair edge and opening edge
**Cause:** Incorrect calculation of opening dimensions
**Solution:** Match opening to stair bounding box exactly

## Reference Files

- `stairedit-scope-pattern.md` - Detailed StairsEditScope usage
- `stair-calculations.md` - Stair dimension calculations
- `positioning-examples.md` - Stair positioning examples
- `floor-openings.md` - Floor opening creation for stairs
- `troubleshooting.md` - Common issues and detailed solutions

## Best Practices

1. **Always use StairsEditScope** - Required for stair creation
2. **Always commit with SimpleFailuresPreprocessor** - Prevents automatic rollback
3. **Calculate run length properly** - Ensure sufficient length for rise
4. **Account for stringer width** - When positioning near walls
5. **Match opening to stair bounding box** - For precise fit
6. **Use horizontal location path** - Start and end points at same Z elevation
7. **Verify after creation** - Check bounding box and dimensions

## Example Usage

For complete working examples, see the reference files, especially `stairedit-scope-pattern.md` and `positioning-examples.md`.
