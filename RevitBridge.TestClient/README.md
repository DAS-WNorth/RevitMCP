# RevitBridge Test Client

A WebSocket test client for testing the RevitBridge plugin functionality.

## Prerequisites

1. Revit 2025 must be running
2. RevitBridge plugin must be loaded (automatically loads when Revit starts)
3. A Revit document should be open

## Running Tests

Navigate to the test client directory and run:

```bash
cd C:\Projects\RevitMCPTest\RevitBridge.TestClient
dotnet run -- <test_name>
```

## Available Tests

### `get_status`
Tests the basic connection and retrieves Revit version information.

```bash
dotnet run -- get_status
```

### `create_wall`
Creates a single wall to test basic code execution.

```bash
dotnet run -- create_wall
```

### `overlapping_walls` ⭐ NEW
Creates two overlapping walls to test the failure handling system. This test demonstrates:
- How warnings are captured and reported
- The `failures` array in the response
- The `transaction_rolled_back` flag
- Detailed failure information including:
  - Severity (Warning/Error)
  - Description
  - Failure Definition ID
  - Affected element IDs

```bash
dotnet run -- overlapping_walls
```

**Expected Output:**
- Transaction should complete successfully (warnings are auto-accepted)
- Should show 1 warning about overlapping walls
- `transaction_rolled_back: false` (warnings don't cause rollback)
- Both wall IDs should be displayed

### `query_all_walls`
Queries all walls in the current document.

```bash
dotnet run -- query_all_walls
```

### `query_selected`
Queries currently selected elements in Revit.

```bash
dotnet run -- query_selected
```

### `take_screenshot`
Takes a screenshot of the active Revit view and opens it automatically.

```bash
dotnet run -- take_screenshot
```

### `all`
Runs all tests in sequence.

```bash
dotnet run -- all
```

## Testing Failure Handling

The `overlapping_walls` test is specifically designed to test the new failure handling implementation in v1.1.0.

### What It Tests

1. **Warning Detection**: Creates overlapping walls which triggers Revit's overlap warning
2. **Automatic Handling**: Verifies warnings are auto-accepted (transaction commits)
3. **Failure Reporting**: Shows complete failure information in the response
4. **No User Interaction**: Confirms no dialog boxes appear in Revit

### Sample Output

```
=== Test: overlapping_walls ===
This test creates two overlapping walls to trigger a warning.

Creating overlapping walls...

✓ Code executed
================
Success: True
Transaction Rolled Back: False
Return Value: Created overlapping walls: 315617 and 315618
Execution Time: 245ms

📋 FAILURES DETECTED:
====================

Failure #1:
  Severity: Warning
  ⚠ Description: Highlighted walls overlap. One of them may be ignored when Revit finds room boundaries.
  Failure ID: a1b2c3d4-5e6f-7a8b-9c0d-1e2f3a4b5c6d
  Failing Elements: [315617, 315618]
  Additional Elements: []

Total failures: 1
```

## Troubleshooting

### "WebSocket Error: No connection could be made"
- Ensure Revit 2025 is running
- Check that the RevitBridge plugin loaded successfully
- Verify port 27015 is not blocked

### "No active document"
- Open a Revit project or create a new one
- Some tests require an open document to work

### No output or timeout
- Check Revit isn't showing any dialog boxes
- Increase the timeout_ms parameter if needed
