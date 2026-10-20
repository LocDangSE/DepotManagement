# API Test Guide

This guide exercises a depot lifecycle through the implemented HTTP API. Requests are based on the current DTOs and enum values. The backend and domain tests compile, but an end-to-end run against SQL Server was not performed for this guide; see the verification notes below.

## 1. Preparation

### Run the API

From the repository root in PowerShell, configure `ConnectionStrings:DefaultConnection` and `Jwt:*` through .NET user secrets as described in the root [README](../README.md), apply migrations, and start the HTTP launch profile:

```powershell
dotnet ef database update --project .\LocDang-DepotManagement\LocDang-DepotManagement.csproj --startup-project .\LocDang-DepotManagement\LocDang-DepotManagement.csproj
dotnet run --project .\LocDang-DepotManagement\LocDang-DepotManagement.csproj --launch-profile http
```

Base URL: `http://localhost:5285`; Swagger UI: `http://localhost:5285/swagger`. Swagger is registered only in the Development environment, which the `http` launch profile selects. Postman or curl can also be used.

### Authentication and required existing records

All controllers other than `POST /api/auth/login` require JWT authentication. Login accepts:

```http
POST /api/auth/login
Content-Type: application/json
```

```json
{
  "username": "<existing-admin-or-operator-username>",
  "password": "<local-password>"
}
```

The response has `accessToken`, `expiresAtUtc`, `userId`, `username`, and `role`. In Swagger, click **Authorize** and enter the token as a bearer token; for other clients send `Authorization: Bearer <accessToken>`. Mutating requests in this guide require Admin or Operator. `GET /api/audit-logs` and `DELETE /api/yards/blocks/{blockId}` require Admin.

### LineOperator endpoints

- `GET /api/line-operators`: Returns active LineOperators sorted alphabetically by Name.
  - Query parameters: `?search=<keyword>` (optional: filters in Code or Name).
  - Status: `200 OK`.
  - Response example:
    ```json
    [
      {
        "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
        "code": "TSTL",
        "name": "TST Line",
        "isActive": true
      }
    ]
    ```

- `POST /api/line-operators`: Creates a new LineOperator (requires Admin or Operator role).
  - Request body:
    ```json
    {
      "code": "TSTL",
      "name": "TST Line"
    }
    ```
  - Validation: `code` is required (2-10 uppercase characters), `name` is required (max 200 characters).
  - Success: `201 Created` with Location header (`/api/line-operators/{id}`) and created DTO.
  - Error:
    - `400 Bad Request` (`DOMAIN_INVALID_VALUE`): missing code/name or invalid length.
    - `409 Conflict` (`LINE_OPERATOR_CODE_ALREADY_EXISTS`): duplicate operator code.

Use that `Id` as both `OwnerId` on the test containers and `LineOperatorId` in Gate-In/Delivery Orders. If the database does not have any LineOperator yet, create one using `POST /api/line-operators`.

## 2. Test data

### Container numbers

The current implementation’s calculation is: map the first ten uppercase characters to ISO 6346 values (letters skip multiples of 11), multiply by `2^index` starting at index 0, sum modulo 11, and write remainder 10 as `X`. The parser only accepts equipment category `U`, `J`, or `Z`, six serial digits, and a numeric or `X` check digit.

These `TSTU` container IDs were calculated and verified with `ContainerNumber.TryParse` and `Iso6346Calculator.CalculateCheckDigit` from the compiled application through a temporary xUnit verification run:

| Container number | Size | Grade at Gate-In | Initial condition | Expected block/position | Purpose |
|---|---:|---|---|---|---|
| `TSTU0000014` | `Feet20` | `A` | `Normal` | `TSTMIX01-010101` | First 20-ft slot |
| `TSTU000002X` | `Feet20` | `B` | `Normal` | `TSTMIX01-030101` | Fills the other half of the broken 40-ft cell |
| `TSTU0000035` | `Feet40` | `A` | `Normal` | logical `TSTMIX01-040101`; physical Bays 05 and 07 | Occupies the next two-slot pair |
| `TSTU0000040` | `Feet20` | `C` | `Normal` | `TSTMIX01-130101` | Terminal unpaired odd bay under current code priority |
| `TSTU0000056` | `Feet20` | `A` | `Normal` | `TSTMIX01-090101` | Starts the next mixed cell |
| `TSTU0000061` | `Feet20` | `B` | `Normal` | `TSTMIX01-110101` | Fills the broken 40-ft cell at Bays 09/11 |
| `TSTU0000077` | `Feet40` | `A` | `Normal` | Not placed; used for negative tests | Only20 and over-tier checks |
| `TSTU0000082` | `Feet20` | `A` | `Normal` | Not placed; used for the covered-container move tests | Blocker for the covered-container move tests |

Equivalent small Python generator (the resulting values were separately checked with the production .NET parser):

```python
letter_values = dict(zip(
    "ABCDEFGHIJKLMNOPQRSTUVWXYZ",
    [10, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 23, 24,
     25, 26, 27, 28, 29, 30, 31, 32, 34, 35, 36, 37, 38],
))

def check_digit(first_ten: str) -> str:
    total = sum(
        (int(char) if char.isdigit() else letter_values[char]) * (1 << index)
        for index, char in enumerate(first_ten)
    )
    remainder = total % 11
    return "X" if remainder == 10 else str(remainder)

for serial in range(1, 9):
    base = f"TSTU{serial:06d}"
    print(base + check_digit(base))
```

The exact allocation priorities are those currently in `Block.FindAvailablePosition`. In a Mixed block the first two 20-foot containers use physical Bays 01 and 03; then a 40-foot container uses logical Bay 04 and occupies physical Bays 05 and 07. With `OddBayCount=14`, the fourth container is allocated to the terminal unpaired Bay 13 before the fallback scan. These expected positions are code-derived and have not been compared to BR-10-07 because that document is absent.

### Blocks and Delivery Orders

| Test record | Values |
|---|---|
| Note | Block codes must **not** contain `-` (position codes are `BLOCK-BBRRTT`); a hyphenated code makes Gate-In fail with `422 BR-06`. |
| Mixed physical block | Code `TSTMIX01`; type `Mixed`; `OddBayCount=14`; `RowCount=1`; `MaxTier=1`; `IsVirtual=false` |
| Stacking test block | Code `TSTSTACK1`; type `Mixed`; `OddBayCount=1`; `RowCount=1`; `MaxTier=2`; `IsVirtual=false` |
| Only20 physical block | Code `TST2001`; type `Only20`; `OddBayCount=2`; `RowCount=1`; `MaxTier=1` (one physical odd-bay slot, Bay 01) |
| Optional virtual block | Code `TSTVIRT01`; type `Mixed`; `IsVirtual=true`; capacity `2` |
| Valid order | Order number `TST-ORDER-VALID`; expiry `2099-12-31`; items `Dry/Feet20/5` and `Dry/Feet40/1` |
| Expired order | Order number `TST-ORDER-EXPIRED`; expiry `2000-01-01`; item `Dry/Feet20/1` |

The test IDs use `TST` as a recognizable prefix. Confirm that these identifiers are unused before sending the create requests. The SQL cleanup below only targets these exact codes and numbers. Change the identifiers consistently if any already exist.

## 3. Main lifecycle (happy path)

### Step 1 — Create the Mixed block

`POST /api/yards/blocks` (Admin or Operator). The API currently accepts `BlockSummaryDto` as its request type, so send its full shape; the service generates the returned ID and slot counts.

```json
{
  "id": "00000000-0000-0000-0000-000000000000",
  "code": "TSTMIX01",
  "type": "Mixed",
  "oddBayCount": 14,
  "rowCount": 1,
  "maxTier": 1,
  "isVirtual": false,
  "virtualCapacity": null,
  "totalSlots": 0,
  "occupiedSlots": 0
}
```

Expected: `201 Created`; response contains a generated `id`, `code`, `type`, dimensions, and `totalSlots` (7 for these dimensions) / `occupiedSlots` (0). Save the response `id` as `<mixedBlockId>`.

Create the Only20 block for negative tests using the same DTO shape, changing `code` to `TST2001`, `type` to `Only20`, `oddBayCount` to `2`, and the ID/count values to zero. Save its returned `id` as `<only20BlockId>`. Expected: `201 Created`, one physical slot (Bay 01; physical slots are materialized only for odd bays).

Create the stacking test block using the same DTO shape with `code: "TSTSTACK1"`, `type: "Mixed"`, `oddBayCount: 1`, `rowCount: 1`, `maxTier: 2`, `isVirtual: false`, and null `virtualCapacity`. Expected: `201 Created`, two physical slots (Bay 01 at Tiers 01 and 02). Save its returned `id` as `<stackBlockId>`.

Create the Virtual block with `POST /api/yards/blocks`:
```json
{
  "code": "TSTVIRT01",
  "isVirtual": true,
  "virtualCapacity": 10
}
```
Expected: `201 Created`; response contains `id`, `code: "TSTVIRT01"`, `isVirtual: true`, `virtualCapacity: 10`, `oddBayCount: 0`, `rowCount: 0`, `maxTier: 0`, `totalSlots: 0`, `occupiedSlots: 0`. Save its returned `id` as `<virtualBlockId>`.

### Step 1.1 — Query blocks, summary, and virtual block containers

1. **List and filter blocks**: `GET /api/yards/blocks?type=Mixed&search=TST`
   - Parameters:
     - `type` (optional): `Only20`, `Only40`, `Mixed`, `Virtual`. Invalid type returns `400 Bad Request` (`DOMAIN_INVALID_VALUE`).
     - `search` (optional): Substring in block code (case-insensitive, trimmed).
   - Expected: `200 OK` with an array of `BlockSummaryDto` sorted by `code`.

2. **Yard 4-Metrics summary**: `GET /api/yards/summary`
   - Expected: `200 OK` with `YardSummaryDto`:
   ```json
   {
     "blocks": { "total": 4, "only20": 1, "only40": 0, "mixed": 2, "virtual": 1 },
     "slots": { "totalSlots": 20, "occupiedSlots": 0, "physicalTotalSlots": 10, "physicalOccupiedSlots": 0, "virtualCapacity": 10, "virtualOccupiedSlots": 0, "occupancyRate": 0.0 },
     "containers": { "total": 0, "feet20": 0, "feet40": 0 },
     "deliveryOrders": { "activeCount": 0, "expiringSoonCount": 0 }
   }
   ```

3. **Virtual block locations & containers**:
   - `GET /api/yards/blocks/<virtualBlockId>/locations`: Returns `200 OK` with empty list `[]` (virtual blocks have no physical slots).
   - `GET /api/yards/blocks/<virtualBlockId>/containers`: Returns `200 OK` with `BlockContainerDto[]` containing containers currently held in the virtual block (`containerId`, `containerNumber`, `size`, `grade`, `condition`, `enteredAt`).

4. **Yard Placement (On Yard Map)**: `POST /api/yards/locations/placements`
   - Used to confirm container placement at a specific slot from the Yard Map:
   ```json
   {
     "containerNumber": "TSTU0000014",
     "blockCode": "TSTMIX01",
     "bay": 1,
     "row": 1,
     "tier": 1
   }
   ```
   - Expected: `200 OK` with `YardSlotDto` (`position: "TSTMIX01-010101"`, `isOccupied: true`, `containerId`, `occupiedSize`).
   - If slot is already occupied: `409 Conflict` (`title: "SLOT_ALREADY_OCCUPIED"`, detail: `"Vị trí đã bị chiếm."`).
   - If rule violated (e.g., no support below, invalid bay parity): `422 Unprocessable Entity` (`title: "BR-04"`).
   - If container or block not found: `404 Not Found`.

5. **Location Availability & Candidate Recommendation (BR-09, BR-10, BR-11)**: `GET /api/yards/locations/availability`
   - Used by Yard Map ("Gate-In · gợi ý vị trí") to suggest the next optimal placement location.
   - **Parameters**:
     - `size` (required, string): `Feet20` or `Feet40`. If omitted or invalid: `400 Bad Request` (`DOMAIN_INVALID_VALUE`).
     - `blockCode` (optional, string): Scope candidate search to a specific block.
       - If block not found: `404 Not Found`.
       - If specified block is Virtual: `422 Unprocessable Entity` (`BR-04`, `"Virtual blocks do not have physical slots."`).
       - If specified block cannot accept container size (e.g., `Only20` with `Feet40`): `422 Unprocessable Entity` (`BR-01`, `"Block cannot accept this container size."`).
   - **Business Rules**:
     - **BR-09 (Block Priority)**:
       - `Feet20`: Prioritizes `Only20` blocks first, then falls back to `Mixed`.
       - `Feet40`: Prioritizes `Only40` blocks first, then falls back to `Mixed`.
       - Virtual blocks are never selected for physical placement.
     - **BR-10 & BR-11 (Placement Order within Block)**:
       - **Mixed Blocks (Carpet Laying Principle)**:
         - `Feet20`: Follows BR-10: (1) Half-filled bay pair containing a 20ft container, (2) Terminal unpaired odd bay if block oddBayCount is odd, (3) Carpet laying in empty pairs (Tier thấp -> Cặp Bay nhỏ -> Row nhỏ).
         - `Feet40`: Follows BR-11 carpet laying: `Tier` (thấp -> cao) -> `BayPair` (nhỏ -> lớn) -> `Row` (nhỏ -> lớn).
           - Any bay pair containing a 20ft container in either bay is skipped for 40ft (BR-07).
           - Tiers above 1 require both underlying odd bays (`FirstOddBay` and `SecondOddBay`) at `tier - 1` to be occupied.
       - **Only40 Blocks**:
         - Order: `Tier` (thấp -> cao) -> `Row` (nhỏ -> lớn) -> `BayPair` (nhỏ -> lớn).
     - **40ft Bay Representation**:
       - For 40ft containers, candidate `bay` is returned as an **even bay** representing the bay pair (`FirstOddBay = 2*bay - 3`, `SecondOddBay = 2*bay - 1`). E.g., `bay: 2` represents physical bays 01 and 03; `bay: 4` represents physical bays 05 and 07.
       - Client submits this exact `bay` to `POST /api/yards/locations/placements` without conversion.
   - **Expected response (`200 OK`)**:
     ```json
     {
       "blockCode": "TSTMIX01",
       "bay": 2,
       "row": 1,
       "tier": 1,
       "isPreferred": true,
       "position": "TSTMIX01-020101"
     }
     ```
   - If no slot is available: `409 Conflict` (`title: "No placement available"`, detail: `"No valid physical slot is currently available for this container size."`).

### Step 2 — Register test containers

Gate-In requires an existing Container, so create the six placement containers, the negative-test container, and the blocker-test container first with `POST /api/containers` (Admin or Operator). The body follows `ContainerCreateRequest`:

```json
{
  "containerNumber": "TSTU0000014",
  "type": "Dry",
  "isoCode": "22G1",
  "size": "Feet20",
  "maxWeightKg": 30480,
  "tareWeightKg": 2200,
  "dateOfManufacture": "2020-01-01",
  "ownerId": "<existing-line-operator-guid>"
}
```

Expected: `201 Created`; response includes `containerNumber`, `type`, `isoCode`, `size`, weights, `ownerId`, and `lifecycle` (null before Gate-In). Repeat for every number in the test-data table, replacing `containerNumber` and `size` with the exact table values; use `Feet40` for `TSTU0000035` and `TSTU0000077`, and use `isoCode: "45G1"` for those 40-ft examples. Use the same existing LineOperator ID for each record. All six placement records plus both negative/blocker test records must be new; duplicate container numbers are rejected.

### Step 3 — Gate-In the first two 20-foot containers

`POST /api/lifecycle/gate-in` with `<mixedBlockId>` and no explicit coordinates. Omitted/null coordinates request automatic allocation within the selected block.

```json
{
  "containerNumber": "TSTU0000014",
  "lineOperatorId": "<existing-line-operator-guid>",
  "grade": "A",
  "condition": "Normal",
  "inbound": {
    "kind": "Truck",
    "reference": "TST-IN-001",
    "occurredOn": "2026-10-08T07:00:00Z"
  },
  "blockId": "<mixedBlockId>",
  "bay": null,
  "row": null,
  "tier": null
}
```

Expected: `201 Created`; `currentPosition` is `TSTMIX01-010101`, `hasOpenStay` is `true`, and `grade` / `condition` match the request. Repeat with `TSTU000002X`, a unique inbound reference, and `grade: "B"`. Its expected `currentPosition` is `TSTMIX01-030101`, demonstrating that a 20-ft container takes one available slot to complete the half-filled pair.

### Step 4 — Gate-In the 40-foot container and remaining 20-foot containers

Use the same request shape, changing `containerNumber`, `size` is already stored on the Container, and inbound reference. Gate-In `TSTU0000035` next. Expected logical `currentPosition`: `TSTMIX01-040101`; the physical location list must show both Bays 05 and 07 occupied by that container with `occupiedSize: "Feet40"`.

Then Gate-In `TSTU0000040`, `TSTU0000056`, and `TSTU0000061` in that order. Expected positions are, respectively, `TSTMIX01-130101`, `TSTMIX01-090101`, and `TSTMIX01-110101`. All are expected to return `201 Created` and `hasOpenStay: true`.

### Step 5 — Read stay/lifecycle and slot occupancy

Call `GET /api/lifecycle/TSTU0000014` and `GET /api/containers/TSTU0000014`. Expected lifecycle summary includes the current position, grade, condition, and `hasOpenStay: true`. `LifecycleSummaryDto` does not expose the raw `StayStatus`; use the SQL checks in Section 5 to see `InYard`.

Call `GET /api/yards/blocks/<mixedBlockId>/locations`; check occupied entries at physical Bays 01, 03, 05, 07, 09, 11, and 13. A 40-foot container appears in two occupied physical slot records but has one logical lifecycle position.

### Step 6 — Report damage / reclassify

`PUT /api/lifecycle/TSTU0000014/condition`:

```json
{
  "condition": "Damaged"
}
```

Expected: `200 OK`; response `condition` is `Damaged`. `GET /api/containers/TSTU0000014` and `GET /api/lifecycle/TSTU0000014` should both report the new condition. For a grade update, `PUT /api/lifecycle/TSTU0000014/grade` with `{"grade":"B"}` returns `200 OK`; the lifecycle response reflects Grade B. `GET /api/lifecycle/TSTU0000014/condition-history` shows damage/reclassification audit entries.

### Step 7 — Create Delivery Orders

`POST /api/orders` (Admin or Operator):

```json
{
  "orderNumber": "TST-ORDER-VALID",
  "lineOperatorId": "<existing-line-operator-guid>",
  "customerTaxCode": "TST-CUSTOMER",
  "customerName": "Depot Test Customer",
  "expiryDate": "2099-12-31",
  "vessel": "TEST VESSEL",
  "voyage": "TEST-001",
  "items": [
    {
      "containerType": "Dry",
      "containerSize": "Feet20",
      "quantity": 5
    },
    {
      "containerType": "Dry",
      "containerSize": "Feet40",
      "quantity": 1
    }
  ]
}
```

Expected: `201 Created`; response includes the generated order `id`, order number, expiry, `status: "Active"`, `totalQuantity: 6`, and `releasedQuantity: 0`. Save its ID as `<validOrderId>`. The owner LineOperator must match the containers, and type/size must match the order items to release.

For the expired-order negative test, post another body with `orderNumber: "TST-ORDER-EXPIRED"`, expiry `"2000-01-01"`, and one `Dry/Feet20` item with quantity `1`. Save the response ID as `<expiredOrderId>`.

### Step 8 — Release a 20-foot and 40-foot container

`POST /api/lifecycle/gate-out` (Admin or Operator):

```json
{
  "containerNumber": "TSTU0000014",
  "deliveryOrderId": "<validOrderId>",
  "outbound": {
    "kind": "Truck",
    "reference": "TST-OUT-001",
    "occurredOn": "2026-10-08T11:00:00Z"
  }
}
```

Expected: `200 OK`; the response reports `hasOpenStay: false`. Gate-Out vacates the slot, records outbound transport information, and increments the matching Delivery Order item’s `releasedQuantity`. Repeat with `TSTU0000035`, the same `<validOrderId>`, and a unique outbound reference to exercise the 40-foot release. SQL should show its two physical slots free and the stay status as `Released`.

### Step 9 — Verify a released stay cannot be edited

`PUT /api/lifecycle/TSTU0000014/grade`:

```json
{
  "grade": "C"
}
```

Expected: `422 Unprocessable Entity`, Problem Details `title: "BR-07"`, `detail: "Released container stay cannot be changed."`

### Step 10 — Move a container to another physical location

The API provides two ways to move an active container. Both require Admin or Operator authorization and a valid physical destination for the container's size.

- Use the **direct move** (`PUT .../move`) to move immediately in one request when the move can be completed directly.
- Use the **staged relocation** (`GET .../relocation-options`, `POST .../relocation`, then `PUT .../complete`) when the move must be tracked as a pending movement. This flow temporarily places the container in a virtual block while reserving the destination.

Do not call both move flows for the same move.

#### Option A — Direct one-step move

First call `GET /api/lifecycle/TSTU0000040` and note its current position. Then choose an available physical destination. You may call `GET /api/lifecycle/TSTU0000040/relocation-options` to see one candidate per eligible physical block.

Call `PUT /api/lifecycle/TSTU0000040/move` with the chosen destination. This endpoint moves the container immediately; it does not create a pending movement or use a virtual block.

```json
{
  "blockCode": "TSTMIX01",
  "bay": 1,
  "row": 1,
  "tier": 1
}
```

The coordinates above are an example only; use a destination that is currently free and valid for the container. For a 40-foot container, `bay` is the logical even bay for the pair of physical odd bays. Expected: `200 OK`; the lifecycle response reports the new `currentPosition`. If the target is occupied, reserved, unsupported, outside the block, or incompatible with the container, the API returns a domain error and does not complete the move.

#### Option B — Staged relocation

This flow reserves the selected physical destination, records a pending movement, and temporarily places the container in a virtual block. Create a virtual block first if the yard does not already have one with available capacity for this container's size. Use `POST /api/yards/blocks` with the `BlockSummaryDto` shape from Step 1, a unique code such as `TSTVIRT01`, `type: "Mixed"`, `isVirtual: true`, and sufficient `virtualCapacity` (for example, `2`). Physical dimensions can be zero for a virtual block.

1. Read the current position with `GET /api/lifecycle/TSTU0000040`. Use that exact position for the `from...` fields.
2. Call `GET /api/lifecycle/TSTU0000040/relocation-options`. Select a returned physical destination. The endpoint returns one candidate per eligible block; it does not reserve the location.
3. Start the staged move with `POST /api/lifecycle/TSTU0000040/relocation`. Supply the current source and selected target:

```json
{
  "containerNumber": "TSTU0000040",
  "fromBlockCode": "TSTMIX01",
  "fromBay": 13,
  "fromRow": 1,
  "fromTier": 1,
  "toBlockCode": "TSTMIX01",
  "toBay": 1,
  "toRow": 1,
  "toTier": 1
}
```

Replace the example source with the container's actual current position and the example destination with the option selected in step 2. For a 40-foot container, the request uses the logical even bay returned by the options API. Expected: `200 OK`; save the response `id` as `<movementId>`. Its status is `Pending`; the container is temporarily in a virtual block and the physical destination is reserved.
4. Complete the move with `PUT /api/lifecycle/TSTU0000040/relocation/<movementId>/complete`. There is no request body. Expected: `200 OK` and movement status `Completed`.
5. Verify with `GET /api/lifecycle/TSTU0000040`; `currentPosition` should now be the chosen physical destination.

The staged flow requires virtual capacity even though the final destination is physical. If no virtual block has capacity, the start request fails with `422 BR-13` and `No virtual block has capacity for relocation.` A pending relocation must be completed before starting another relocation for that container.

## 4. Negative tests

Run each occupancy-dependent case while its involved containers are active and before releasing them. Domain-rule errors use `422`; invalid values use `400`; no placement from the availability endpoint is `409`. Error bodies are `application/problem+json`.
Run the no-free-candidate row immediately after Step 4, while all six placement containers still occupy `TSTMIX01`; Steps 8 and 10 later release or move containers.

| Situation | Request | Expected response |
|---|---|---|
| Incorrect check digit | `POST /api/containers` with the Step 2 body, `containerNumber: "TSTU0000015"` | `400`; `title: "CONTAINER_INVALID_NUMBER"`, detail `Container number must be a valid ISO 6346 number.` |
| Serial is not six digits | `POST /api/containers` with `containerNumber: "TSTU12345"` and otherwise valid Step 2 fields | `400`; `CONTAINER_INVALID_NUMBER` and the same ISO 6346 detail |
| Gate-In duplicate active stay | Repeat Step 3 for `TSTU000002X` while its stay is active | `422`; `BR-12`, detail `Container already has an open stay.` |
| Release without a matching Delivery Order | Gate-Out an active test container with `deliveryOrderId: "00000000-0000-0000-0000-000000000000"` | `422`; `BR-07`, detail `Delivery order not found.` |
| Release with expired Delivery Order | Gate-Out active `TSTU0000056` with `<expiredOrderId>` and a valid outbound object | `422`; `BR-07`, detail `Delivery order cannot release this container.` |
| Release container with no active Stay | Gate-Out `TSTU0000077` with `<validOrderId>` and a valid outbound object, before it has a successful Gate-In | `422`; `BR-12`, detail `Container has no active stay.` |
| Put 40-ft in Only20 block | Gate-In `TSTU0000077` (Feet40) with `blockId: "<only20BlockId>"`, no explicit coordinates | `422`; `BR-10`, detail `No valid placement slot is available after rechecking the block. Choose another block or try again.` |
| Shrink a block through an occupied bay | `PUT /api/yards/blocks/<mixedBlockId>` using the Step 1 DTO shape, unchanged code/type/maxTier, but `oddBayCount: 12` while `TSTU0000040` occupies Bay 13 | `422`; `BR-03`, detail `Cannot shrink a block through occupied bays.` |
| Tier exceeds MaxTier | Gate-In `TSTU0000077` into `<mixedBlockId>` with `bay: 4`, `row: 1`, `tier: 2` and all three coordinates present | `422`; `BR-04`, detail `Position is outside the block.` |
| Out-of-range coordinate | `GET /api/yards/blocks/<mixedBlockId>/locations/0/1/1` | `422`; `BR-06`, detail `Yard position components must be between 1 and 99.` |
| Malformed `BLOCK-010203` position string | `GET /api/yards/blocks/<mixedBlockId>/locations/TSTMIX01-010101` | `404` route mismatch: this API accepts integer route segments, not a position-code string. `YardPosition.Parse` is not exposed as a controller request contract. |
| No free candidate after filling the Mixed block | `GET /api/yards/locations/availability?size=Feet20&blockCode=TSTMIX01` after all six placed test containers occupy all seven slots | `409`; title `No placement available`, detail `No valid physical slot is currently available for this container size.` |
| Invalid container size query parameter | `GET /api/yards/locations/availability?size=InvalidSize` | `400`; `title: "DOMAIN_INVALID_VALUE"`, detail `Container size is required and must be Feet20 or Feet40.` |
| Availability query for virtual block | `GET /api/yards/locations/availability?size=Feet40&blockCode=TSTVIRT01` | `422`; `title: "BR-04"`, detail `Virtual blocks do not have physical slots.` |
| Availability query for incompatible block | `GET /api/yards/locations/availability?size=Feet40&blockCode=TST2001` | `422`; `title: "BR-01"`, detail `Block cannot accept this container size.` |
| Invalid block type query parameter | `GET /api/yards/blocks?type=NonExistentType` | `400`; `title: "DOMAIN_INVALID_VALUE"`, detail `Invalid block type filter. Valid values: Only20, Only40, Mixed, Virtual.` |
| Virtual block with zero or negative capacity | `POST /api/yards/blocks` with `isVirtual: true, virtualCapacity: 0` | `422`; `title: "BR-06"`, detail `Virtual block capacity must be a positive integer.` |
| Virtual block with physical dimensions | `POST /api/yards/blocks` with `isVirtual: true, virtualCapacity: 5, oddBayCount: 14` | `422`; `title: "BR-06"`, detail `Virtual block cannot have physical dimensions (bay, row, tier).` |
| Physical block with virtual capacity | `POST /api/yards/blocks` with `isVirtual: false, virtualCapacity: 5, oddBayCount: 14, rowCount: 1, maxTier: 1` | `422`; `title: "BR-06"`, detail `Physical block cannot have virtual capacity.` |
| Resize virtual block | `PUT /api/yards/blocks/<virtualBlockId>` with any resize request | `422`; `title: "BR-08"`, detail `Virtual blocks cannot be resized.` |
| Placement into occupied slot | `POST /api/yards/locations/placements` targeting `TSTMIX01-010101` when occupied | `409`; `title: "SLOT_ALREADY_OCCUPIED"`, detail `Vị trí đã bị chiếm.` |

The Gate-Out examples require an `outbound` object with non-empty `reference`, and valid `TransportKind` enum values such as `Truck`. The service checks for a stay/order before mutation; no release is expected from these failing requests.

### Container covered from above — removal and move must be blocked

Run this after Step 10's successful direct and staged move examples and after the negative placement checks above. `TSTU000002X` must still be active at `TSTMIX01-030101`; the failed placement tests do not create a stay for `TSTU0000082`.

1. Move `TSTU000002X` into the isolated stacking block with `PUT /api/lifecycle/TSTU000002X/move`:

```json
{
  "blockCode": "TSTSTACK1",
  "bay": 1,
  "row": 1,
  "tier": 1
}
```

Expected: `200 OK`, `currentPosition: "TSTSTACK1-010101"`.
2. Gate-In `TSTU0000082` (20 ft) into `<stackBlockId>` explicitly at Bay 01, Row 01, Tier 02, using a unique inbound reference. Expected: `201 Created`, `currentPosition: "TSTSTACK1-010201"`. It is directly above `TSTU000002X`.
3. Confirm the obstruction using `GET /api/retrieval/TSTU000002X/blocking`. Expected: one blocker, `TSTU0000082`, at `TSTSTACK1-010201`. `GET /api/retrieval/TSTU000002X/plan` should also list that blocker and a relocation step for it.
4. Try a direct move of the covered container to the free Only20 slot:

```http
PUT /api/lifecycle/TSTU000002X/move
Content-Type: application/json
```

```json
{
  "blockCode": "TST2001",
  "bay": 1,
  "row": 1,
  "tier": 1
}
```

Expected: `422 Unprocessable Entity`, `title: "BR-13"`, `detail: "Blocking containers must be relocated before moving."` `GET /api/lifecycle/TSTU000002X` must still report `TSTSTACK1-010101`.
5. Try the staged path with the same source and target by posting to `/api/lifecycle/TSTU000002X/relocation`:

```json
{
  "containerNumber": "TSTU000002X",
  "fromBlockCode": "TSTSTACK1",
  "fromBay": 1,
  "fromRow": 1,
  "fromTier": 1,
  "toBlockCode": "TST2001",
  "toBay": 1,
  "toRow": 1,
  "toTier": 1
}
```

Expected: the same `422 BR-13` detail. The lifecycle position remains unchanged; no pending movement is created and `TST2001-010101` remains unoccupied. The SQL query in Section 5 should show no `ContainerMovements` row for `TSTU000002X`.
6. As a related removal check, try Gate-Out for `TSTU000002X` with `<validOrderId>` and a unique outbound reference. Expected: `422 BR-13`, `detail: "Blocking containers must be relocated before gate-out."` The stay remains active.
7. Move the blocker `TSTU0000082` first: get its available destination from `GET /api/lifecycle/TSTU0000082/relocation-options` and use a returned `TSTMIX01` option in its direct move request, leaving `TST2001-010101` free. Then `GET /api/retrieval/TSTU000002X/blocking` should return an empty list. Retrying the direct move of `TSTU000002X` to `TST2001-010101` should now return `200 OK` and update its `currentPosition` to `TST2001-010101`.

For relocation, `GET /api/lifecycle/<containerNumber>/relocation-options` returns one available physical destination per eligible block. Candidate selection follows the block placement priorities, preferring lower tiers, then lower rows, then earlier bay pairs; Mixed blocks still apply their broken-cell and unpaired-bay priorities.

### Rehandle Context API

`GET /api/rehandle/context` (or `GET /api/retrieval/context`) supports the 3-step rehandling flow:
- Query parameters:
  - `containerNumber` (optional, string): Scope to a specific target container number.
  - `orderNumber` (optional, string): Scope to a delivery order number.
  - `deliveryOrderId` (optional, GUID): Scope to a delivery order GUID.
- Returns `200 OK` with `RehandleContextDto`:
  - `target`: Target container details (number, size, type, line operator, current position components, grade, condition).
  - `blockers`: List of blocking containers above the target with their position and size.
  - `column`: Complete column slots from highest block tier down to Tier 1, each with `tier`, `position`, `isOccupied`, `containerNumber`, `size`, and `status` (`target`, `blocking`, `normal`, `empty`).
  - `deliveryOrder`: Matched delivery order metadata (order number, line operator, status, items quantity).
  - `candidates`: List of in-yard candidate containers matching order criteria with their `blockingCount` and `isImmediatelyReady` flag.
  - `relocationSuggestions`: Carpet-laying relocation options for each blocker.

## 5. Verify persisted data (SQL Server)

Run these queries in the test database after each stage. The schema and column names below are from the EF Core mappings/migrations. A 40-foot lifecycle position is represented by its even logical bay in `ContainerStays`, while `YardSlots` contains the two odd physical bay rows.

### Container condition and current Stay position

```sql
SELECT c.ContainerNumber, c.Size, c.Condition AS ContainerCondition,
       s.Grade, s.Condition AS StayCondition, s.Status,
       s.CurrentPosition_BlockCode, s.CurrentPosition_Bay,
       s.CurrentPosition_Row, s.CurrentPosition_Tier
FROM dbo.Containers AS c
LEFT JOIN dbo.ContainerStays AS s ON s.ContainerId = c.Id
WHERE c.ContainerNumber IN
    ('TSTU0000014', 'TSTU000002X', 'TSTU0000035', 'TSTU0000040',
     'TSTU0000056', 'TSTU0000061', 'TSTU0000077')
ORDER BY c.ContainerNumber, s.Inbound_OccurredOn;
```

After Gate-In, placed containers should have `Status = 'InYard'`; after the report-damage request, both condition columns should be `Damaged` for `TSTU0000014`. After Gate-Out, the corresponding stay should have `Status = 'Released'`.

### Physical slot occupancy and 40-foot two-slot mapping

```sql
SELECT b.Code, ys.Position_Bay, ys.Position_Row, ys.Position_Tier,
       ys.IsOccupied, ys.ContainerId, c.ContainerNumber, ys.OccupiedSize,
       ys.ReservedForMovementId
FROM dbo.YardSlots AS ys
JOIN dbo.Blocks AS b ON b.Id = ys.BlockId
LEFT JOIN dbo.Containers AS c ON c.Id = ys.ContainerId
WHERE b.Code = 'TSTMIX01'
ORDER BY ys.Position_Tier, ys.Position_Bay, ys.Position_Row;
```

`TSTU0000035` should occupy physical Bays 05 and 07, both with the same `ContainerId` and `OccupiedSize = 'Feet40'`. A released container should no longer occupy any slot.

### Delivery Order and release quantities

```sql
SELECT o.OrderNumber, o.ExpiryDate, o.Status,
       i.ContainerType, i.ContainerSize, i.Quantity, i.ReleasedQuantity
FROM dbo.DeliveryOrders AS o
JOIN dbo.DeliveryOrderItems AS i ON i.DeliveryOrderId = o.Id
WHERE o.OrderNumber IN ('TST-ORDER-VALID', 'TST-ORDER-EXPIRED')
ORDER BY o.OrderNumber, i.ContainerType, i.ContainerSize;
```

### Movement, position history, and audits (when applicable)

```sql
SELECT m.Id, c.ContainerNumber, m.Status, m.Source_BlockCode,
       m.Source_Bay, m.Target_BlockCode, m.Target_Bay, m.CreatedAt, m.CompletedAt
FROM dbo.ContainerMovements AS m
JOIN dbo.Containers AS c ON c.Id = m.ContainerId
WHERE c.ContainerNumber IN
    ('TSTU0000014', 'TSTU000002X', 'TSTU0000035', 'TSTU0000040',
     'TSTU0000056', 'TSTU0000061', 'TSTU0000077', 'TSTU0000082');

SELECT c.ContainerNumber, h.BlockCode, h.Bay, h.Row, h.Tier, h.IsVirtual
FROM dbo.ContainerStayPositionHistory AS h
JOIN dbo.ContainerStays AS s ON s.Id = h.ContainerStayId
JOIN dbo.Containers AS c ON c.Id = s.ContainerId
WHERE c.ContainerNumber IN
    ('TSTU0000014', 'TSTU000002X', 'TSTU0000035', 'TSTU0000040',
     'TSTU0000056', 'TSTU0000061', 'TSTU0000077', 'TSTU0000082')
ORDER BY c.ContainerNumber, h.Id;
```

## 6. Cleanup — SQL Server, preview first, rollback by default

There are no API delete endpoints for Containers, Delivery Orders, Stays, or movement/history rows. `DELETE /api/yards/blocks/{blockId}` only removes an empty, unreserved block. The script below scopes deletes to the exact test container numbers, block codes, and order numbers. It does not delete the existing LineOperator, user, or their unrelated audit records.

Run only after selecting the isolated test database. First inspect the preview result sets. The final command is `ROLLBACK` by default; change it to `COMMIT` only after reviewing all preview counts and confirming the exact matches. The child-first order follows the actual FK relationships: audit rows and movement/history rows; stays and order items; physical slots; containers and orders; then blocks.

```sql
-- Confirm the selected database is the isolated depot test database before running.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @TestContainers TABLE (ContainerNumber nvarchar(11) PRIMARY KEY);
INSERT INTO @TestContainers (ContainerNumber) VALUES
    ('TSTU0000014'), ('TSTU000002X'), ('TSTU0000035'), ('TSTU0000040'),
    ('TSTU0000056'), ('TSTU0000061'), ('TSTU0000077'), ('TSTU0000082');

DECLARE @TestBlockCodes TABLE (Code nvarchar(20) PRIMARY KEY);
INSERT INTO @TestBlockCodes (Code) VALUES
    ('TSTMIX01'), ('TST2001'), ('TSTSTACK1'), ('TSTVIRT01');

DECLARE @TestOrderNumbers TABLE (OrderNumber nvarchar(50) PRIMARY KEY);
INSERT INTO @TestOrderNumbers (OrderNumber) VALUES
    ('TST-ORDER-VALID'), ('TST-ORDER-EXPIRED');

DECLARE @ContainerIds TABLE (Id uniqueidentifier PRIMARY KEY);
INSERT INTO @ContainerIds (Id)
SELECT c.Id
FROM dbo.Containers AS c
JOIN @TestContainers AS t ON t.ContainerNumber = c.ContainerNumber;

DECLARE @BlockIds TABLE (Id uniqueidentifier PRIMARY KEY);
INSERT INTO @BlockIds (Id)
SELECT b.Id
FROM dbo.Blocks AS b
JOIN @TestBlockCodes AS t ON t.Code = b.Code;

DECLARE @OrderIds TABLE (Id uniqueidentifier PRIMARY KEY);
INSERT INTO @OrderIds (Id)
SELECT o.Id
FROM dbo.DeliveryOrders AS o
JOIN @TestOrderNumbers AS t ON t.OrderNumber = o.OrderNumber;

DECLARE @StayIds TABLE (Id uniqueidentifier PRIMARY KEY);
INSERT INTO @StayIds (Id)
SELECT s.Id
FROM dbo.ContainerStays AS s
JOIN @ContainerIds AS c ON c.Id = s.ContainerId;

DECLARE @MovementIds TABLE (Id uniqueidentifier PRIMARY KEY);
INSERT INTO @MovementIds (Id)
SELECT m.Id
FROM dbo.ContainerMovements AS m
JOIN @ContainerIds AS c ON c.Id = m.ContainerId;

-- Review exact parent records and row counts before committing.
SELECT c.Id, c.ContainerNumber FROM dbo.Containers AS c
JOIN @ContainerIds AS t ON t.Id = c.Id;
SELECT b.Id, b.Code FROM dbo.Blocks AS b
JOIN @BlockIds AS t ON t.Id = b.Id;
SELECT o.Id, o.OrderNumber FROM dbo.DeliveryOrders AS o
JOIN @OrderIds AS t ON t.Id = o.Id;

SELECT 'AuditLogs' AS TableName, COUNT_BIG(*) AS RowsToDelete
FROM dbo.AuditLogs AS a
WHERE (a.EntityName = 'Container' AND a.EntityId IN (SELECT CONVERT(nvarchar(36), Id) FROM @ContainerIds))
   OR (a.EntityName = 'Block' AND a.EntityId IN (SELECT CONVERT(nvarchar(36), Id) FROM @BlockIds))
   OR (a.EntityName = 'DeliveryOrder' AND a.EntityId IN (SELECT CONVERT(nvarchar(36), Id) FROM @OrderIds))
   OR (a.EntityName = 'ContainerMovement' AND a.EntityId IN (SELECT CONVERT(nvarchar(36), Id) FROM @MovementIds))
UNION ALL
SELECT 'ContainerMovements', COUNT_BIG(*)
FROM dbo.ContainerMovements AS m JOIN @ContainerIds AS c ON c.Id = m.ContainerId
UNION ALL
SELECT 'DeliveryOrderItems', COUNT_BIG(*)
FROM dbo.DeliveryOrderItems AS i JOIN @OrderIds AS o ON o.Id = i.DeliveryOrderId
UNION ALL
SELECT 'ContainerStayPositionHistory', COUNT_BIG(*)
FROM dbo.ContainerStayPositionHistory AS h JOIN @StayIds AS s ON s.Id = h.ContainerStayId
UNION ALL
SELECT 'ContainerStays', COUNT_BIG(*)
FROM dbo.ContainerStays AS s JOIN @StayIds AS t ON t.Id = s.Id
UNION ALL
SELECT 'YardSlots', COUNT_BIG(*)
FROM dbo.YardSlots AS ys
WHERE ys.BlockId IN (SELECT Id FROM @BlockIds)
   OR ys.ContainerId IN (SELECT Id FROM @ContainerIds)
UNION ALL
SELECT 'Containers', COUNT_BIG(*)
FROM dbo.Containers AS c JOIN @ContainerIds AS t ON t.Id = c.Id
UNION ALL
SELECT 'DeliveryOrders', COUNT_BIG(*)
FROM dbo.DeliveryOrders AS o JOIN @OrderIds AS t ON t.Id = o.Id
UNION ALL
SELECT 'Blocks', COUNT_BIG(*)
FROM dbo.Blocks AS b JOIN @BlockIds AS t ON t.Id = b.Id;

-- Child rows first. The filters are restricted to the exact test IDs above.
DELETE a
FROM dbo.AuditLogs AS a
WHERE (a.EntityName = 'Container' AND a.EntityId IN (SELECT CONVERT(nvarchar(36), Id) FROM @ContainerIds))
   OR (a.EntityName = 'Block' AND a.EntityId IN (SELECT CONVERT(nvarchar(36), Id) FROM @BlockIds))
   OR (a.EntityName = 'DeliveryOrder' AND a.EntityId IN (SELECT CONVERT(nvarchar(36), Id) FROM @OrderIds))
   OR (a.EntityName = 'ContainerMovement' AND a.EntityId IN (SELECT CONVERT(nvarchar(36), Id) FROM @MovementIds));

DELETE m FROM dbo.ContainerMovements AS m
JOIN @ContainerIds AS c ON c.Id = m.ContainerId;

DELETE h FROM dbo.ContainerStayPositionHistory AS h
JOIN @StayIds AS s ON s.Id = h.ContainerStayId;

DELETE s FROM dbo.ContainerStays AS s
JOIN @StayIds AS t ON t.Id = s.Id;

DELETE i FROM dbo.DeliveryOrderItems AS i
JOIN @OrderIds AS o ON o.Id = i.DeliveryOrderId;

DELETE ys
FROM dbo.YardSlots AS ys
WHERE ys.BlockId IN (SELECT Id FROM @BlockIds)
   OR ys.ContainerId IN (SELECT Id FROM @ContainerIds);

DELETE c FROM dbo.Containers AS c
JOIN @ContainerIds AS t ON t.Id = c.Id;

DELETE o FROM dbo.DeliveryOrders AS o
JOIN @OrderIds AS t ON t.Id = o.Id;

DELETE b FROM dbo.Blocks AS b
JOIN @BlockIds AS t ON t.Id = b.Id;

-- These counts should all be zero if COMMIT is selected.
SELECT 'Containers' AS TableName, COUNT_BIG(*) AS RowsRemaining
FROM dbo.Containers AS c JOIN @TestContainers AS t ON t.ContainerNumber = c.ContainerNumber
UNION ALL
SELECT 'Blocks', COUNT_BIG(*)
FROM dbo.Blocks AS b JOIN @TestBlockCodes AS t ON t.Code = b.Code
UNION ALL
SELECT 'DeliveryOrders', COUNT_BIG(*)
FROM dbo.DeliveryOrders AS o JOIN @TestOrderNumbers AS t ON t.OrderNumber = o.OrderNumber
UNION ALL
SELECT 'DeliveryOrderItems', COUNT_BIG(*)
FROM dbo.DeliveryOrderItems AS i JOIN @OrderIds AS o ON o.Id = i.DeliveryOrderId
UNION ALL
SELECT 'ContainerStays', COUNT_BIG(*)
FROM dbo.ContainerStays AS s JOIN @ContainerIds AS c ON c.Id = s.ContainerId
UNION ALL
SELECT 'ContainerStayPositionHistory', COUNT_BIG(*)
FROM dbo.ContainerStayPositionHistory AS h JOIN @StayIds AS s ON s.Id = h.ContainerStayId
UNION ALL
SELECT 'ContainerMovements', COUNT_BIG(*)
FROM dbo.ContainerMovements AS m JOIN @ContainerIds AS c ON c.Id = m.ContainerId
UNION ALL
SELECT 'YardSlots', COUNT_BIG(*)
FROM dbo.YardSlots AS ys
WHERE ys.BlockId IN (SELECT Id FROM @BlockIds)
   OR ys.ContainerId IN (SELECT Id FROM @ContainerIds)
UNION ALL
SELECT 'AuditLogs', COUNT_BIG(*)
FROM dbo.AuditLogs AS a
WHERE (a.EntityName = 'Container' AND a.EntityId IN (SELECT CONVERT(nvarchar(36), Id) FROM @ContainerIds))
   OR (a.EntityName = 'Block' AND a.EntityId IN (SELECT CONVERT(nvarchar(36), Id) FROM @BlockIds))
   OR (a.EntityName = 'DeliveryOrder' AND a.EntityId IN (SELECT CONVERT(nvarchar(36), Id) FROM @OrderIds))
   OR (a.EntityName = 'ContainerMovement' AND a.EntityId IN (SELECT CONVERT(nvarchar(36), Id) FROM @MovementIds));

-- Review previews/counts; keep ROLLBACK unless you deliberately approve the cleanup.
ROLLBACK;
-- After review, replace the ROLLBACK above with COMMIT to persist the scoped cleanup.
```

The only identity column in these test-related tables is `ContainerStayPositionHistory.Id`. It is intentionally not reset: identity gaps are normal and do not affect application behavior. GUID primary keys are generated by the application. Login audit events for the pre-existing user are deliberately retained because they are not uniquely identifiable as test-container/order records.

## 7. Troubleshooting

| Symptom | Likely cause | Action |
|---|---|---|
| `401 Unauthorized` / `403 Forbidden` | Missing/expired JWT or insufficient role | Login again; use Admin/Operator for mutations and Admin for audit search/block deletion. |
| Startup fails on `Jwt:Key` | Missing/short key or un-replaced config placeholder | Set a local random key of at least 32 UTF-8 bytes using user secrets. |
| SQL connection/restore error | SQL Server unavailable, wrong database auth, or migrations not applied | Check the local connection string and run `dotnet ef database update` against the isolated test database. |
| `400 CONTAINER_INVALID_NUMBER` | Bad length, category, serial, or check digit | Use one of the verified numbers in Section 2. |
| `400` container/LineOperator not found | Gate-In references a container not created, or the owner/operator GUID is absent | Create the container first and select a real existing LineOperator ID. |
| `422 BR-12` open stay | A second Gate-In was attempted before release | Use a different test container, or release the active stay first. |
| `422 BR-07` on release | Order absent/inactive/expired, owner mismatch, or no quantity matching type and size | Check `DeliveryOrderItems`, order expiry/status, owner ID, and `releasedQuantity`. |
| `409 No placement available` | No valid free physical slot for the requested size | Check block type, occupancy, two-slot 40-ft capacity, and lower-tier support. |
| `422 BR-03` resizing a block | An occupied bay/row would be removed | Move or release the container before shrinking. |
| Gate-In returns 422 without giving a position | Incomplete explicit coordinates, missing BlockId, invalid bay parity, max tier, or occupied/reserved slot | Supply all three coordinates with BlockId or omit all three for automatic placement. |
| SQL concurrency tests are skipped | `DEPOT_TEST_SQLSERVER` is unset | Configure an isolated SQL Server connection string before running those tests; never use production. |
