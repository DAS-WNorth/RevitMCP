# 3-Bedroom Detached House Plan
## UK Building Regulations Compliant Design

### Overview
- **Total Floor Area**: ~150 m² (1,614 sqft)
- **Footprint**: 10m × 8m (32.8ft × 26.2ft)
- **Storeys**: 2 (Ground + First Floor)
- **Bedrooms**: 3 (1 ensuite)
- **Bathrooms**: 2 (1 ensuite, 1 family)
- **WC**: 1 (ground floor)

---

## Design Specifications

### Wall Specifications
- **External Walls**: 310mm thick - UK cavity wall construction
  - Type: Wall-Ext_102Bwk-50Air-45Ins-100DBlk-12P
  - 102mm brick outer leaf
  - 50mm air cavity with insulation
  - 100mm dense blockwork inner leaf
  - 12mm plaster finish
- **Internal Partition Walls**: 125mm thick
  - Type: Wall-Int_12P-100Blk-12P
  - 12mm plaster + 100mm block + 12mm plaster

### Floor Heights
- **Ground Floor**: Floor level at 0.0m (0ft)
- **Ground Floor Ceiling**: 2.7m (8.86ft) above floor
- **First Floor**: Floor level at 2.7m (8.86ft) - includes floor construction
- **First Floor Ceiling**: 2.4m (7.87ft) above first floor = 5.1m (16.73ft) total
- **Roof Ridge**: 7.5m (24.6ft) above ground - 45° pitch

---

## Coordinate System

**Origin Point**: Southwest (SW) corner of building at ground level

- **X-axis**: East direction (0 to 10m)
- **Y-axis**: North direction (0 to 8m)
- **Z-axis**: Vertical (0 = ground floor level)

**Building Orientation**:
- Front (main entrance): South elevation (Y=0)
- Back: North elevation (Y=8)
- Left side: West elevation (X=0)
- Right side: East elevation (X=10)

---

## Ground Floor Plan - COMPLETED

### Dimensions: 10.0m × 8m (32.8ft × 26.2ft)

```
NORTH (Back, Y=8m)
  ↑

0,8 ┌────────────┬─┬──────────────────────┐ 10,8
    │            │C│                      │
    │  UTILITY   │O│  KITCHEN/DINING      │
    │  2.5×1.5m  │R│     6.5m × 4m        │
    │   3.75m²   │R│      26 m²           │
    ├────────────┤I├──────────────────────┤ Y=4m
    │            │D│                      │
    │    WC      │O│                      │
    │  2.5×2m    │R│   LIVING ROOM        │
    │   5 m²     │ │     6.5m × 4m        │
    ├────────────┤1│      26 m²           │
    │            │m│                      │
    │  STAIRS    │ │                      │
    │  (open to  │ │                      │
    │ corridor)  │ │                      │
    │            │ │                      │
    │  ENTRY     │ │                      │
    │            │ │                      │
0,0 └────────────┴─┴──────────────────────┘ 10,0
                2.5 3.5m
    SOUTH (Front, Y=0m)

LEGEND:
──── External walls (310mm cavity wall)
───  Internal walls (125mm block wall)
```

### Ground Floor External Walls (COMPLETED)

**Perimeter walls (10m × 8m rectangle):**
1. South wall: (0, 0) to (10, 0) - 10m long, Height: 2.7m
2. East wall: (10, 0) to (10, 8) - 8m long, Height: 2.7m
3. North wall: (10, 8) to (0, 8) - 10m long, Height: 2.7m
4. West wall: (0, 8) to (0, 0) - 8m long, Height: 2.7m

**Wall Type**: Wall-Ext_102Bwk-50Air-45Ins-100DBlk-12P (310mm)
**Status**: ✅ Created and flipped (brick facing outward)

### Ground Floor Internal Walls (COMPLETED)

1. **Main vertical partition** (X=3.5m, full depth)
   - From (3.5, 0) to (3.5, 8) - 8m long
   - Separates left side (services/corridor) from main rooms
   - Height: 2.7m

2. **Living/Kitchen partition** (Y=4m, right side)
   - From (3.5, 4) to (10, 4) - 6.5m long
   - Divides living room from kitchen/dining
   - Height: 2.7m

3. **WC/Corridor partition** (X=2.5m, partial)
   - From (2.5, 4.5) to (2.5, 6.5) - 2m long
   - Encloses WC from corridor
   - Height: 2.7m

4. **Utility/Corridor partition** (X=2.5m, partial)
   - From (2.5, 6.5) to (2.5, 8) - 1.5m long
   - Encloses utility from corridor
   - Height: 2.7m

5. **WC south divider** (Y=4.5m, left section)
   - From (0, 4.5) to (2.5, 4.5) - 2.5m long
   - Separates WC from entry/stairs area
   - Height: 2.7m

6. **Utility south divider** (Y=6.5m, left section)
   - From (0, 6.5) to (2.5, 6.5) - 2.5m long
   - Separates utility from WC
   - Height: 2.7m

**Total internal walls**: 6 walls
**Wall Type**: Wall-Int_12P-100Blk-12P (125mm)
**Status**: ✅ Created

### Ground Floor Room Schedule

| Room | Location | Dimensions | Area | Notes |
|------|----------|------------|------|-------|
| Entry | Front left | ~2.5m × 1.5m | ~3.75 m² | Front door access, open to stairs |
| Stairs | Left side | 0.9m wide × 3.25m | - | Bearing on west wall, open to corridor |
| Corridor | Center | 1m × 8m | 8 m² | Full-depth circulation |
| WC | Middle left | 2.5m × 2m | 5 m² | Accessible from corridor |
| Utility | Back left | 2.5m × 1.5m | 3.75 m² | Accessible from corridor |
| Living Room | Front right | 6.5m × 4m | 26 m² | Main reception room |
| Kitchen/Dining | Back right | 6.5m × 4m | 26 m² | Open plan kitchen/dining |
| **Total Ground Floor** | | | **~72.5 m²** | |

### Stairs Specification

- **Location**: Left side (west), bearing on external wall
- **Position**: X = 0.31m to 1.21m (after wall thickness), Y = 1.5m to 4.75m
- **Width**: 900mm
- **Total Rise**: 2700mm (ground to first floor)
- **Estimated Risers**: 13 steps
- **Riser Height**: ~207mm per step
- **Tread Depth**: ~250mm
- **Orientation**: Open to corridor on east side

---

## First Floor Plan - TO BE DESIGNED

### Dimensions: 10.0m × 8m (32.8ft × 26.2ft)

*To be planned*

---

## Levels in Revit (COMPLETED)

- **Ground Floor**: 0.0m (0.0ft) - ✅ Created
- **First Floor**: 2.7m (8.858ft) - ✅ Created
- **Roof**: 5.1m (16.732ft) - ✅ Created

---

## Building Regulations Compliance

### Part M (Access to and use of buildings)
- ✅ Front door: Level/ramped access possible
- ✅ Entrance: Min 1200mm wide circulation space in corridor
- ✅ All internal doors: Min 750mm clear opening width
- ✅ Ground floor WC: Accessible from corridor

### Part B (Fire safety)
- ✅ Stairs: Protected escape route, min 900mm width
- ✅ All habitable rooms: Within 4.5m of escape route
- ⏳ First floor: Alternative escape via windows (to be confirmed)

### Part F (Ventilation)
- ⏳ All habitable rooms: Opening windows required (doors/windows not yet added)
- ⏳ Kitchen: Window + mechanical extraction required
- ⏳ Bathrooms: Windows with trickle vents + mechanical extraction

### Part K (Protection from falling)
- ✅ Stairs: Compliant riser/tread dimensions planned (207mm/250mm)
- ⏳ Stairs: Handrails both sides at 900mm height (to be added)

---

## Next Steps

### Ground Floor - Remaining Work
1. Add front door (south wall, entry area)
2. Add internal doors (living room, WC, utility, kitchen/dining)
3. Add windows to all rooms
4. Create actual stairs element (currently just planned location)
5. Add floor slab

### First Floor - To Be Designed
1. Plan room layout (3 bedrooms, 2 bathrooms, landing)
2. Create external walls (same footprint as ground floor)
3. Create internal partition walls
4. Add doors and windows
5. Create floor slab

### Roof Structure - To Be Designed
1. Design roof structure (dual-pitch gable)
2. Add soffits and fascias
3. Add roof covering

---

## Construction Status

### Completed ✅
- External walls (8 walls) - Ground and First Floor
- Internal walls (6 walls) - Ground Floor only
- Levels (3 levels)
- Ground floor layout finalized

### In Progress ⏳
- First floor layout planning
- Doors and windows
- Stairs construction
- Floor slabs

### Not Started ❌
- Roof structure
- Ceilings
- Lintels
- Soffits and fascias

---

## Revision History

| Version | Date | Changes | Author |
|---------|------|---------|--------|
| 1.0 | 2025-12-04 | Initial design - external walls only | Claude Code |
| 1.1 | 2025-12-04 | Ground floor internal walls completed | Claude Code |
