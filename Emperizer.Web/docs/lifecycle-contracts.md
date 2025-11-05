# Lifecycle Contracts (Testing / HTTP http://127.0.0.1:7293)

Authoritative routes and example payloads for the Testing profile. All calls are HTTP only.

---

## Seed (Admin test helper)
**POST** `/api/lifecycle/admin/test/seed-new`

**Request**
```json
{ "symbol": "EUR_USD", "direction": "Long", "alertPrice": 1.07500 }
```

**200**
```json
{ "id": 14, "state": "New" }
```

---

## Promote: New → Tracking (Admin)
**POST** `/api/lifecycle/admin/promote/new-to-tracking`

**Request**
```json
{ "id": 14, "bid": 1.07470, "ask": 1.07530 }
```

**200/204**
```json
{ "id": 14, "state": "Tracking" }
```

**Idempotency:** repeating should return **200/204** with no change.

---

## Promote: Tracking → Active (Tracking scope)
**POST** `/api/lifecycle/tracking/activate`

**Request**
```json
{ "id": 14, "bid": 1.07440, "ask": 1.07560 }
```

**200/204**
```json
{ "id": 14, "state": "Active" }
```

**Idempotency:** repeating should return **200/204** with no change.

---

## Exit (Admin)
**POST** `/api/lifecycle/admin/exit`

**Request**
```json
{ "id": 14, "exitPrice": 1.07620, "reason": "smoke" }
```

**200/204**
```json
{ "id": 14, "state": "Exited" }
```

---

## Close (Admin)
**POST** `/api/lifecycle/admin/close-active`

**Request**
```json
{ "id": 14 }
```

**200/204**
```json
{ "id": 14, "state": "Closed" }
```

---

## Health
**GET** `/healthz` → `{ "ok": true, "env": "Testing", "time": "..." }`  
**GET** `/version` → `{ "version": "..." }`  
**GET** `/api/health/summary` → quick app+db summary

---

### Notes
- Always use **HTTP** at **http://127.0.0.1:7293** in **Testing**.
- Request/response shapes here are the **source of truth** for tests and UI.
