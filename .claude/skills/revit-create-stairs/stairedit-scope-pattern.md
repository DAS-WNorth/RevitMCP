# StairsEditScope Pattern

This document explains the critical StairsEditScope pattern required for creating stairs in Revit.

## Why StairsEditScope is Required

Unlike other Revit elements, stairs cannot be created with a simple `Transaction`. They require:
1. **StairsEditScope:** A special transaction group wrapper for stair operations
2. **Explicit Commit:** Must call `stairEdit.Commit()` with an `IFailuresPreprocessor`
3. **Proper Disposal:** If EditScope is disposed without commit, stairs are automatically rolled back

## The Problem Without SimpleFailuresPreprocessor

**Wrong approach (stairs will NOT persist):**
```csharp
StairsEditScope stairEdit = new StairsEditScope(doc, "Create Staircase");
ElementId stairsId = stairEdit.Start(baseLevel.Id, topLevel.Id);

using (Transaction trans = new Transaction(doc, "Add Stair Run"))
{
    trans.Start();
    // ... create stairs run ...
    trans.Commit();
}

// WRONG: EditScope disposed without commit - stairs will disappear!
```

**Correct approach:**
```csharp
StairsEditScope stairEdit = new StairsEditScope(doc, "Create Staircase");
ElementId stairsId = stairEdit.Start(baseLevel.Id, topLevel.Id);

using (Transaction trans = new Transaction(doc, "Add Stair Run"))
{
    trans.Start();
    // ... create stairs run ...
    trans.Commit();
}

// CORRECT: Commit with IFailuresPreprocessor
stairEdit.Commit(new SimpleFailuresPreprocessor());
```

## SimpleFailuresPreprocessor Implementation

The `SimpleFailuresPreprocessor` is a minimal implementation of `IFailuresPreprocessor`:

**Location:** `RevitBridge/SimpleFailuresPreprocessor.cs`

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

**Purpose:** Tells Revit to continue with the operation and not automatically roll back.

## Complete Working Pattern

```csharp
// Get levels
var levels = new FilteredElementCollector(doc)
    .OfClass(typeof(Level))
    .Cast<Level>()
    .OrderBy(l => l.Elevation)
    .ToList();

var level1 = levels[0];
var level2 = levels[1];

// Define stair dimensions
double stairWidth = 1000.0 / 304.8; // 1000mm in feet
double centerlineX = 860.0 / 304.8; // Position
double startY = 1000.0 / 304.8;
double endY = 5000.0 / 304.8;

// Create StairsEditScope
StairsEditScope stairEdit = new StairsEditScope(doc, "Create Staircase");
ElementId stairsId = stairEdit.Start(level1.Id, level2.Id);

// Create stair run in a transaction
using (Transaction trans = new Transaction(doc, "Add Stair Run"))
{
    trans.Start();

    // Location path must be horizontal (same Z for start and end)
    XYZ startPoint = new XYZ(centerlineX, startY, level1.Elevation);
    XYZ endPoint = new XYZ(centerlineX, endY, level1.Elevation);
    Line locationPath = Line.CreateBound(startPoint, endPoint);

    // Create straight run
    var run = Autodesk.Revit.DB.Architecture.StairsRun.CreateStraightRun(
        doc,
        stairsId,
        locationPath,
        Autodesk.Revit.DB.Architecture.StairsRunJustification.Center
    );

    // Set run width
    run.ActualRunWidth = stairWidth;

    trans.Commit();
}

// CRITICAL: Commit EditScope with preprocessor
stairEdit.Commit(new SimpleFailuresPreprocessor());

return "Stairs created successfully";
```

## CodeExecutor Configuration

For `SimpleFailuresPreprocessor` to be accessible in execute_code, the CodeExecutor must reference the RevitBridge assembly.

**Required in CodeExecutor.cs:**

```csharp
// Add to compilation references (around line 87)
MetadataReference.CreateFromFile(typeof(App).Assembly.Location)

// Add to using statements in wrapped code (around line 61)
using RevitBridge;
```

**Project file must include:**
```xml
<Compile Include="SimpleFailuresPreprocessor.cs" />
```

## Verification Pattern

After creating stairs, verify they exist:

```csharp
// Query for stairs
var stairs = new FilteredElementCollector(doc)
    .OfCategory(BuiltInCategory.OST_Stairs)
    .WhereElementIsNotElementType()
    .FirstOrDefault();

if (stairs != null)
{
    // Success - stairs exist
    BoundingBoxXYZ bbox = stairs.get_BoundingBox(null);
    double widthMm = (bbox.Max.X - bbox.Min.X) * 304.8;
    double lengthMm = (bbox.Max.Y - bbox.Min.Y) * 304.8;
    return $"Stairs created: {widthMm:F0}mm wide × {lengthMm:F0}mm long";
}
else
{
    return "Error: Stairs were not created";
}
```

## Key Takeaways

1. **StairsEditScope is mandatory** - Cannot create stairs without it
2. **Must commit with IFailuresPreprocessor** - SimpleFailuresPreprocessor is the minimal implementation
3. **Disposal without commit = rollback** - Stairs will disappear if EditScope is disposed without commit
4. **RevitBridge reference required** - CodeExecutor must reference RevitBridge assembly
5. **Horizontal location path** - Start and end points must have same Z coordinate
6. **Verify after creation** - Always query to confirm stairs exist

## Historical Note

This pattern was discovered through iterative debugging in this project. Previous attempts without `SimpleFailuresPreprocessor` resulted in stairs being created within the transaction but disappearing afterward due to automatic rollback on EditScope disposal.

The solution was found by:
1. Researching Revit API documentation for StairsEditScope.Commit()
2. Understanding that Commit() requires an IFailuresPreprocessor parameter
3. Creating SimpleFailuresPreprocessor class
4. Adding RevitBridge assembly reference to CodeExecutor
5. Testing and confirming stairs persist with this pattern
