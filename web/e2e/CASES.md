# Pulse E2E Case Catalog: B-K

A is implemented in `e2e/a-access.spec.ts` and is not repeated here. B, C, D, and E are implemented in `e2e/b-auth.spec.ts`, `e2e/c-site.spec.ts`, `e2e/d-quote.spec.ts`, and `e2e/e-create-order.spec.ts`.

Total: 180 cases.

| Area | Name | Count |
| --- | --- | ---: |
| B | Authentication and onboarding | 20 |
| C | Hospital site | 15 |
| D | Order quote and pricing | 20 |
| E | Order creation and idempotency | 25 |
| F | Order read and cancellation | 20 |
| G | Rider order actions | 25 |
| H | Notifications | 15 |
| I | Routing and map | 15 |
| J | Rider and dispatch | 15 |
| K | Admin | 10 |

## Labels

- `Browser`: Playwright UI test.
- `Browser mock`: UI test with a mocked HTTP response.
- `API`: real API call with a real Keycloak token.
- `API fault`: API test that needs a controlled external-service fault.
- `Existing .NET`: already covered by backend integration or unit tests; still useful at E2E level only where UI or cross-layer risk exists.

E2E identities:

- `H`: `e2e.hospital.v2.20261202190506@pulse.local` with a saved site.
- `H0`: `e2e.hospital-no-site.v2@pulse.local` without a saved site.
- `R`: `e2e.rider@pulse.local`.
- `A`: `e2e.admin@pulse.local`.

Passwords stay in `e2e/support/.env.local` and must never be printed.

Some fault cases need a controlled fault fixture. Do not stop shared Keycloak or shared API processes without approval.

## B - Authentication and onboarding (20)

Suggested spec: `e2e/b-auth.spec.ts`.

B takes about 4.5 minutes because the real login and signup rate limits are kept.

| ID | Case | Setup | Action | Expected | Type | Existing .NET |
| --- | --- | --- | --- | --- | --- | --- |
| B01 | Unknown email cannot sign in | No matching user | POST login with unknown email and valid-looking password | 401 `INVALID_CREDENTIALS`; generic email-or-password message | API | None |
| B02 | Wrong password cannot sign in | Existing `H` | POST login with correct email and wrong password | 401 `INVALID_CREDENTIALS`; no token fields | API | None |
| B03 | Login body missing both fields | None | POST login with `{}` | 400 validation problem; no token | API | None |
| B04 | Login email is not an email | None | POST login with `not-an-email` | 400 validation problem | API | None |
| B05 | Login email exceeds 256 characters | None | POST login with 257-character email | 400 validation problem | API | None |
| B06 | Login password is shorter than 8 characters | None | POST login with 7-character password | 400 validation problem | API | None |
| B07 | Login password exceeds 128 characters | None | POST login with 129-character password | 400 validation problem | API | None |
| B08 | Hospital signup body is empty | None | POST signup with `{}` | 400 validation problem; no hospital row | API | `AuthTests.Signup_MissingFields_ReturnsValidationError` |
| B09 | Hospital name is one character | None | POST signup with name `A` | 400 validation problem | API | `AuthTests.Signup_ShortName_ReturnsValidationError` |
| B10 | Hospital name is whitespace only | None | POST signup with name containing spaces only | 400 validation problem after trim | API | `AuthTests.Signup_WhitespaceHospitalName_ReturnsValidationError` |
| B11 | Hospital name exceeds 200 characters | None | POST signup with 201-character name | 400 validation problem | API | `AuthTests.Signup_HospitalNameTooLong_ReturnsValidationError` |
| B12 | Signup email is malformed | None | POST signup with `bad@@pulse.local` | 400 validation problem | API | `AuthTests.Signup_InvalidEmail_ReturnsValidationError` |
| B13 | Signup email exceeds 256 characters | None | POST signup with 257-character email | 400 validation problem | API | `AuthTests.Signup_EmailTooLong_ReturnsValidationError` |
| B14 | Signup password is shorter than 15 characters | None | POST signup with 14-character password | 400 validation problem | API | `AuthTests.Signup_PasswordTooShort_ReturnsValidationError` |
| B15 | Signup password exceeds 72 characters | None | POST signup with 73-character password | 400 validation problem | API | None |
| B16 | Signup duplicate database email is rejected | Existing `H` email | POST signup with `H` email | 409 `ACCOUNT_EXISTS`; no second hospital row | API | `AuthTests.Signup_DuplicateEmailInDb_ReturnsConflictAndCallsNoKeycloak` |
| B17 | Signup survives Keycloak being unavailable | Covered by the .NET integration test; no E2E fault fixture | POST signup with fresh email | 503 `SIGNUP_UNAVAILABLE`; no hospital row remains | Existing .NET | `AuthTests.Signup_KeycloakUnavailable_Returns503AndRemovesHospitalRow` |
| B18 | Signup rolls back when Keycloak already has the email | Keycloak-only user with email not in hospital table | POST signup with that email | 409 `ACCOUNT_EXISTS`; hospital row removed | API | `AuthTests.Signup_KeycloakConflict_ReturnsConflictAndRemovesHospitalRow` |
| B19 | Signup UI rejects a one-character hospital name | Open `/signup` | Fill one-character name, valid email, valid password and matching confirmation; submit | Inline name error; no signup request | Browser | None |
| B20 | Signup UI rejects mismatched passwords | Open `/signup` | Fill valid name and email, valid password, different confirmation; submit | Inline `Passwords do not match.`; no signup request | Browser | None |

## C - Hospital site (15)

Suggested spec: `e2e/c-site.spec.ts`.

Run on Chromium only because one disposable hospital is shared across C13-C15. C03 and C07-C12 use `H0`.

| ID | Case | Setup | Action | Expected | Type | Existing .NET |
| --- | --- | --- | --- | --- | --- | --- |
| C01 | Site read requires authentication | No token | GET `/api/v1/hospitals/me/site` | 401 | API | `SitesTests.GetHospitalSite_Unauthenticated_ReturnsUnauthorized` |
| C02 | Rider cannot read hospital site | `R` token | GET `/api/v1/hospitals/me/site` | 403 | API | `SitesTests.GetHospitalSite_AsRider_ReturnsForbidden` |
| C03 | Missing site returns not found and empty browser form | `H0` with no site | GET site with `H0` token; open `/app/site` in browser | API 404 `HOSPITAL_SITE_NOT_FOUND`; page shows empty add-site form | API + browser | `SitesTests.GetHospitalSite_Missing_ReturnsNotFound` |
| C04 | Site write requires authentication | No token | PUT site with valid body | 401 | API | `SitesTests.SaveHospitalSite_Unauthenticated_ReturnsUnauthorized` |
| C05 | Rider cannot write hospital site | `R` token | PUT site with valid body | 403 | API | `SitesTests.SaveHospitalSite_AsRider_ReturnsForbidden` |
| C06 | Site body missing fields | `H` | PUT site with empty object | 400 validation problem | API | `SitesTests.SaveHospitalSite_MissingFields_ReturnsValidationError` |
| C07 | Site name is whitespace only | `H0` with no site | PUT site with whitespace name | 400 `VALIDATION_FAILED`; no site saved | API | `SitesTests.SaveHospitalSite_WhitespaceName_ReturnsValidationFailed` |
| C08 | Site name exceeds 128 characters | `H0` with no site | PUT site with 129-character name | 400 validation problem | API | `SitesTests.SaveHospitalSite_NameTooLong_ReturnsValidationFailed` |
| C09 | Site address is whitespace only | `H0` with no site | PUT site with whitespace address | 400 `VALIDATION_FAILED`; no site saved | API | `SitesTests.SaveHospitalSite_WhitespaceAddress_ReturnsValidationFailed` |
| C10 | Site address exceeds 256 characters | `H0` with no site | PUT site with 257-character address | 400 validation problem | API | `SitesTests.SaveHospitalSite_AddressTooLong_ReturnsValidationFailed` |
| C11 | Site latitude is out of range | `H0` with no site | PUT site with latitude `90.0001` | 400 validation problem | API | `SitesTests.SaveHospitalSite_OutOfRangeCoordinates_ReturnsValidationError` |
| C12 | Site longitude is out of range | `H0` with no site | PUT site with longitude `-180.0001` | 400 validation problem | API | `SitesTests.SaveHospitalSite_CoordinateOutOfRange_ReturnsValidationFailed` |
| C13 | First site save creates the site | Disposable hospital | PUT valid site; repeat GET | 201 with `Location`; GET returns saved values | API | None |
| C14 | Coordinate change inside the 3-day cooldown is refused | Disposable hospital with site saved now | PUT same name and address with different coordinates | 409 `HOSPITAL_LOCATION_COOLDOWN`; coordinates unchanged | API | `SitesTests.SaveHospitalSite_LocationChangeWithinCooldown_ReturnsConflict` |
| C15 | Name-only change inside cooldown succeeds | Disposable hospital with site saved now | PUT new name and address with unchanged coordinates | 200; coordinates unchanged; next change time preserved | API | `SitesTests.SaveHospitalSite_NameOnlyChangeDuringCooldown_Succeeds` |

## D - Order quote and pricing (20)

Suggested spec: `e2e/d-quote.spec.ts`.

Run on Chromium only because one disposable second hospital is shared across D11 and D17.

| ID | Case | Setup | Action | Expected | Type | Existing .NET |
| --- | --- | --- | --- | --- | --- | --- |
| D01 | Quote requires authentication | No token | GET `/api/v1/orders/quote` with seeded site ids | 401 | API | `AuthorizationMatrixTests.OrdersEndpoints_Unauthenticated_ReturnUnauthorized` |
| D02 | Rider cannot request a quote | `R` token | GET quote with seeded site ids | 403 | API | `AuthorizationMatrixTests.OrdersEndpoints_WrongRole_ReturnForbidden` |
| D03 | Quote without pickup id is rejected | `H` token | GET quote with only dropoff id | 400 validation problem | API | None |
| D04 | Quote without dropoff id is rejected | `H` token | GET quote with only pickup id | 400 validation problem | API | None |
| D05 | Quote with a malformed site id is rejected | `H` token | GET quote with `pickupSiteId=abc` | 400 validation problem | API | None |
| D06 | Quote with the same pickup and dropoff is refused | `H` site id | GET quote using the hospital site for both sides | 422 `DELIVERY_SITES_IDENTICAL` | API | `OrderAdversarialTests.Quote_SamePickupAndDropoff_ReturnsRuleViolation` |
| D07 | Quote with an unknown pickup site is refused | `H` token | GET quote with random pickup id and valid dropoff | 422 `PICKUP_SITE_NOT_FOUND` | API | None |
| D08 | Quote with an unknown dropoff site is refused | `H` token | GET quote with valid pickup and random dropoff | 422 `DROPOFF_SITE_NOT_FOUND` | API | None |
| D09 | Hospital without a site cannot quote | `H0` token | GET quote with two different seeded public sites | 422 `HOSPITAL_SITE_REQUIRED` | API | None |
| D10 | Quote with neither side owned by the hospital is refused | `H` token | GET quote using two public sites | 422 `HOSPITAL_SITE_REQUIRED` | API | None |
| D11 | Quote using another hospital site is refused | Disposable second hospital site | GET quote with `H` own site pickup and other hospital dropoff | 422 `SITE_NOT_ALLOWED` | API | None for quote; Create is covered by `OrderAdversarialTests.Create_OtherSiteBelongsToAnotherHospital_ReturnsRuleViolation` |
| D12 | Quote returns all three priorities | `H` with site and public site | GET quote | 200; options contain `Routine`, `Urgent`, `Stat` in server order | API | `OrderAdversarialTests.Quote_ReturnsAllPrioritiesWithoutCreatingOrder` |
| D13 | Routine price uses the routine multiplier | Pickup and dropoff with known distance | GET quote | `round((2000 + 250 * km) * 1.0, 2)` | API | Partial: `Quote_ReturnsAllPrioritiesWithoutCreatingOrder` |
| D14 | Urgent price uses the urgent multiplier | Pickup and dropoff with known distance | GET quote | `round((2000 + 250 * km) * 1.5, 2)` | API | Partial: `Quote_ReturnsAllPrioritiesWithoutCreatingOrder` |
| D15 | Stat price uses the stat multiplier | Pickup and dropoff with known distance | GET quote | `round((2000 + 250 * km) * 2.0, 2)` | API | Partial: `Quote_ReturnsAllPrioritiesWithoutCreatingOrder` |
| D16 | Quote deadlines match priority | `H` with site and public site | GET quote | Routine 1440, Urgent 240, Stat 90 minutes | API | Partial: `Quote_ReturnsAllPrioritiesWithoutCreatingOrder` |
| D17 | Two different sites at the same point charge base fee only | Disposable second hospital with site at public-site coordinates | GET quote with public pickup and disposable hospital own site | Distance 0; each priority price is base fee times multiplier | API | None |
| D18 | Quote does not create an order | `H` with site | Count orders before and after quote | Count unchanged; outbox/event check stays in .NET | API | `Quote_ReturnsAllPrioritiesWithoutCreatingOrder` |
| D19 | Quote failure shows retry in the browser | Mock quote response as 503 | Open `/app/orders/new`, choose pickup site | `Could not check prices`; `Try again` visible; create button disabled | Browser mock | None |
| D20 | New order page without a site shows the add-site action | `H0` | Open `/app/orders/new` | `No saved site`; `Add site` link; order form absent | Browser | None |

## E - Order creation and idempotency (25)

Suggested spec: `e2e/e-create-order.spec.ts`.

Run on Chromium only because one disposable second hospital is shared across E21-E25.

Status: Final. Last run: Chromium only, 25 passed in 2.4m. H uses one create-order rate-limit wait; E22-E24 run on the disposable second hospital.

| ID | Case | Setup | Action | Expected | Type | Existing .NET |
| --- | --- | --- | --- | --- | --- | --- |
| E01 | Create order requires authentication | No token | POST order with valid body and key | 401 | API | `AuthorizationMatrixTests.OrdersEndpoints_Unauthenticated_ReturnUnauthorized` |
| E02 | Rider cannot create an order | `R` token | POST order with valid body and key | 403 | API | `AuthorizationMatrixTests.OrdersEndpoints_WrongRole_ReturnForbidden` |
| E03 | Create order without idempotency key is refused | `H` with site and public site | POST valid body without header | 400 `MISSING_IDEMPOTENCY_KEY` | API | `OrderAdversarialTests.Create_MissingIdempotencyKey_ReturnsBadRequest` |
| E04 | Whitespace idempotency key is refused | `H` with site | POST with header containing spaces only | 400 `MISSING_IDEMPOTENCY_KEY` | API | `OrderAdversarialTests.Create_WhitespaceIdempotencyKey_ReturnsBadRequest` |
| E05 | Idempotency key over 128 characters is refused | `H` with site | POST with 129-character key | 400 `IDEMPOTENCY_KEY_TOO_LONG` | API | `OrderAdversarialTests.Create_IdempotencyKeyOverMaxLength_ReturnsBadRequest` |
| E06 | Idempotency key at 128 characters is accepted | `H` with site | POST with 128-character key | 201; key stored at full length | API | `OrderAdversarialTests.Create_IdempotencyKeyAtMaxLength_Succeeds` |
| E07 | Create without pickup id is rejected | `H` with site | POST body missing `pickupSiteId` | 400 validation problem | API | Partial: `Create_MissingRequiredFields_ReturnsValidationError` |
| E08 | Create without dropoff id is rejected | `H` with site | POST body missing `dropoffSiteId` | 400 validation problem | API | Partial: `Create_MissingRequiredFields_ReturnsValidationError` |
| E09 | Create without priority is rejected | `H` with site | POST body missing `priority` | 400 validation problem | API | Partial: `Create_MissingRequiredFields_ReturnsValidationError` |
| E10 | Create without sample type is rejected | `H` with site | POST body missing `sampleType` | 400 validation problem | API | Partial: `Create_MissingRequiredFields_ReturnsValidationError` |
| E11 | Unknown priority string is rejected | `H` with site | POST with `priority=emergency` | 400 validation problem | API | `Create_InvalidEnumString_ReturnsBadRequest` |
| E12 | Numeric priority is rejected | `H` with site | POST with `priority=2` | 400 validation problem | API | `Create_NumericEnum_ReturnsBadRequest` |
| E13 | Empty create body is rejected | `H` with site and key | POST `{}` | 400 validation problem | API | `Create_EmptyBody_ReturnsValidationError` |
| E14 | Malformed JSON create body is rejected | `H` with site and key | POST truncated JSON | 400; no order | API | `ProtocolAdversarialTests.MalformedJson_ReturnsBadRequest` |
| E15 | Wrong create content type is rejected | `H` with site and key | POST JSON body as `text/plain` | 415 or 400; no order | API | `ProtocolAdversarialTests.WrongContentType_ReturnsUnsupportedMediaTypeOrBadRequest` |
| E16 | Oversized create body is rejected | `H` with site and key | POST body above server limit | 413 or 400; no order | API | `ProtocolAdversarialTests.OversizedBody_Returns413Or400` |
| E17 | Unknown pickup site is refused | `H` with site | POST with random pickup id | 422 `PICKUP_SITE_NOT_FOUND` | API | `Create_PickupSiteNotFound_ReturnsRuleViolation` |
| E18 | Unknown dropoff site is refused | `H` with site | POST with random dropoff id | 422 `DROPOFF_SITE_NOT_FOUND` | API | `Create_DropoffSiteNotFound_ReturnsRuleViolation` |
| E19 | Same pickup and dropoff is refused | `H` with site | POST using hospital site twice | 422 `DELIVERY_SITES_IDENTICAL` | API | `Create_SamePickupAndDropoff_ReturnsRuleViolation` |
| E20 | Hospital without a site cannot create | `H0` | POST with two different seeded public sites | 422 `HOSPITAL_SITE_REQUIRED` | API | `Create_HospitalWithoutOwnSite_ReturnsRuleViolation` |
| E21 | Another hospital site cannot be used | Disposable second hospital site | POST with `H` own site pickup and other hospital dropoff | 422 `SITE_NOT_ALLOWED` | API | `Create_OtherSiteBelongsToAnotherHospital_ReturnsRuleViolation` |
| E22 | Replayed key with the same body returns the same order | Disposable second hospital with site; one created order | POST same body and key again | 200; same order id; order count unchanged after replay | API | `Create_IdempotencyReplaySameBody_ReturnsOkAndNoDuplicate` |
| E23 | Reused key with a different body is refused | Disposable second hospital with site; one created order | POST same key with different priority | 409 `IDEMPOTENCY_KEY_REUSED`; original order unchanged | API | `Create_IdempotencyKeyReusedWithDifferentBody_ReturnsConflict` |
| E24 | Two simultaneous requests with one key create one order | Disposable second hospital with site | Send two create requests with same key and body at the same time | Both succeed with one order id; one order row; one order event | API | `Create_ConcurrentSameIdempotencyKey_CreatesSingleOrder` |
| E25 | Same idempotency key is isolated by hospital | Two hospitals with sites | Each hospital creates an order with the same key | Two separate orders; one per hospital | API | None |

## F - Order read and cancellation (20)

Spec: `e2e/f-orders.spec.ts` (Chromium only, 17 E2E cases).

Run F on Chromium only because the suite uses one disposable second hospital and shared orders. F13, F14, and F16 stay as `Existing .NET` only because the live API cannot create those states safely.

Status: Final. Last run: Chromium only, 17 passed in 44.9s.

| ID | Case | Setup | Action | Expected | Type | Existing .NET |
| --- | --- | --- | --- | --- | --- | --- |
| F01 | Order list requires authentication | No token | GET `/api/v1/orders` | 401 | API | `AuthorizationMatrixTests.OrdersEndpoints_Unauthenticated_ReturnUnauthorized` |
| F02 | Rider cannot list hospital orders | `R` token | GET `/api/v1/orders` | 403 | API | `AuthorizationMatrixTests.OrdersEndpoints_WrongRole_ReturnForbidden` |
| F03 | Order list page below 1 is rejected | `H` token | GET orders with `page=0` | 400 validation problem | API | `OrderAdversarialTests.List_PageBelowOne_ReturnsValidationProblem` |
| F04 | Order list page size above 100 is rejected | `H` token | GET orders with `pageSize=101` | 400 validation problem | API | `OrderAdversarialTests.List_PageSizeAboveMax_ReturnsValidationProblem` |
| F05 | Unknown order status filter is rejected | `H` token | GET orders with `status=lost` | 400 `INVALID_STATUS` | API | `OrderAdversarialTests.List_InvalidStatusFilter_ReturnsBadRequest` |
| F06 | Order list with from after to is rejected | `H` token | GET orders with `from` after `to` | 400 `INVALID_DATE_RANGE` | API | `OrderAdversarialTests.List_FromAfterTo_ReturnsBadRequest` |
| F07 | Order list page beyond the last page is empty | `H` token | GET orders with a very large page | 200; empty `items`; total count preserved | API | `OrderAdversarialTests.ListOrders_PageBeyondRange_ReturnsEmptyItems` |
| F08 | Hospital cannot read another hospital's order | Two hospitals with orders | GET other hospital order as `H` | 404 `ORDER_NOT_FOUND` | API | `OrderAdversarialTests.GetById_OtherHospital_ReturnsNotFound` |
| F09 | Unknown order id returns not found | `H` token | GET random order id | 404 `ORDER_NOT_FOUND` | API | None |
| F10 | Hospital cannot read another hospital's tracking | Two hospitals with orders | GET other hospital tracking | 404 `ORDER_NOT_FOUND` | API | `OrderAdversarialTests.GetTracking_OtherHospital_ReturnsNotFound` |
| F11 | Tracking of an unassigned order returns no rider location | `H` order in `Pending` | GET tracking | 200; location null; no stack trace | API | None |
| F12 | Hospital cannot cancel another hospital's order | Two hospitals with orders | POST cancel other hospital order | 404 `ORDER_NOT_FOUND` | API | `OrderAdversarialTests.Cancel_OtherHospital_ReturnsNotFound` |
| F13 | Delivered order cannot be cancelled | Order in `Delivered` | POST cancel | 409 `ORDER_CANNOT_BE_CANCELLED` | Existing .NET | `Cancel_DeliveredOrder_ReturnsConflict` |
| F14 | Delivery-failed order cannot be cancelled | Order in `DeliveryFailed` | POST cancel | 409 `ORDER_CANNOT_BE_CANCELLED` | Existing .NET | `Cancel_DeliveryFailedOrder_ReturnsConflict` |
| F15 | Cancelling an already cancelled order replays the stored response | Order already cancelled | POST cancel again | 200; same fee and rule version; no second event | API | `Cancel_AlreadyCancelled_ReplaysStoredResponse` |
| F16 | Cancel without an active cancellation rule returns 503 | No active rule | POST cancel a live order | 503 `CANCELLATION_UNAVAILABLE` | Existing .NET | `Cancel_NoActiveCancellationRule_ReturnsServiceUnavailable` |
| F17 | Browser rejects a reversed date filter before calling the API | Open `/app/orders` | Set `From` later than `To`; apply | Inline date error; no list request | Browser | None |
| F18 | Browser shows a retry panel when order list fails | Mock list response as 500 | Open `/app/orders` | `Could not load orders`; retry button visible | Browser mock | None |
| F19 | Browser shows a safe error for a missing order | Mock order detail as 404 | Open `/app/orders/<random>` | `Could not load this order`; no stack trace | Browser mock | None |
| F20 | Dismissing the cancel confirmation sends no request | Open a cancellable order | Click `Cancel order`; dismiss browser confirm | One confirm shown; no cancel call; status unchanged | Browser mock | None |

## G - Rider order actions (25)

Spec: `e2e/g-rider-order.spec.ts` (Chromium only, 22 live E2E cases).

Status: Complete. All 22 live cases passed in a full G run on the direct Neon connection. G11 is now dispatch-free: it uses the already-assigned main order, moves it through the hospital cancel-request flow, and proves the rider cannot move it once cancelled. G cleanup sets the disposable rider unavailable and cancels the main and unassigned orders after the run.

| ID | Case | Setup | Action | Expected | Type | Existing .NET |
| --- | --- | --- | --- | --- | --- | --- |
| G01 | Status update requires authentication | No token | POST order status | 401 | API | `AuthorizationMatrixTests.OrdersEndpoints_Unauthenticated_ReturnUnauthorized` |
| G02 | Hospital cannot update rider status | `H` token | POST order status | 403 | API | `AuthorizationMatrixTests.OrdersEndpoints_WrongRole_ReturnForbidden` |
| G03 | Status update without status is rejected | Assigned `R`; order in `Accepted` | POST `{}` | 400 validation problem | API | `UpdateStatus_MissingStatus_ReturnsValidationError` |
| G04 | Unsupported rider status is rejected | Assigned `R`; order in `Accepted` | POST `status=Pending` | 400 `ORDER_STATUS_NOT_SUPPORTED` | API | `UpdateStatus_UnsupportedStatus_ReturnsBadRequest` |
| G05 | Invalid status jump is refused | Assigned `R`; order in `Accepted` | POST `status=Delivered` | 409 `ORDER_STATUS_INVALID`; status unchanged | API | `UpdateStatus_InvalidTransition_ReturnsConflict` |
| G06 | Rider cannot update an unassigned order | `R`; order not assigned | POST valid status | 404 `ORDER_NOT_FOUND` | API | `UpdateStatus_OrderNotAssignedToRider_ReturnsNotFound` |
| G07 | Unapproved rider cannot update status | Unapproved rider assigned in fixture | POST valid status | 403 | Existing .NET | `UpdateStatus_UnapprovedRider_ReturnsForbidden` |
| G08 | Repeated same status is idempotent | Assigned `R`; order `PickedUp` | POST `status=PickedUp` twice | Both 200; one transition event | API | None |
| G09 | Delivery failed without a reason is rejected | Assigned `R`; order `InTransit` | POST `status=DeliveryFailed` without reason | 400 `DELIVERY_FAILED_REASON_REQUIRED` | API | `UpdateStatus_DeliveryFailedWithoutReason_ReturnsBadRequest` |
| G10 | Delivery-failed reason over 256 characters is rejected | Assigned `R`; order `InTransit` | POST `status=DeliveryFailed` with 257-character reason | 400 validation problem | API | `UpdateStatus_DeliveryFailedReasonTooLong_ReturnsValidationError` |
| G11 | Cancelled order cannot be moved by rider | Assigned `R`; order moved to `Cancelled` through the hospital cancel-request flow | POST `status=InTransit` | 409 `ORDER_STATUS_INVALID` | API | `UpdateStatus_CancelledOrder_ReturnsConflict` |
| G12 | Temperature report requires authentication | No token | POST temperature | 401 | API | None |
| G13 | Hospital cannot report temperature | `H` token | POST temperature | 403 | API | None |
| G14 | Temperature below -50 is rejected | Assigned `R`; order `PickedUp` | POST `temperatureC=-50.1` | 400 validation problem | API | None |
| G15 | Temperature above 50 is rejected | Assigned `R`; order `PickedUp` | POST `temperatureC=50.1` | 400 validation problem | API | None |
| G16 | Temperature without reading id is rejected | Assigned `R`; order `PickedUp` | POST `readingId=null` | 400 validation problem | API | None |
| G17 | Reading id over 128 characters is rejected | Assigned `R`; order `PickedUp` | POST 129-character reading id | 400 validation problem | API | None |
| G18 | Duplicate reading id with same payload replays | Assigned `R`; order `PickedUp` | POST same reading twice | Both 200; one reading row; one latest value | Existing .NET | `ReportTemperature_DuplicateReadingId_ReplaysWithoutDuplicateEffect` |
| G19 | Reading id reused with a different temperature is refused | Assigned `R`; one reading stored | POST same reading id with different temperature | 409 `READING_ID_REUSED` | API | None |
| G20 | Temperature on an unassigned order is refused | `R`; order not assigned | POST valid temperature | 404 `ORDER_NOT_FOUND` | API | `ReportTemperature_NotAssignedToRider_ReturnsNotFound` |
| G21 | Temperature before pickup is refused | Assigned `R`; order `Accepted` | POST valid temperature | 409 `TEMPERATURE_NOT_ALLOWED` | API | `ReportTemperature_InvalidStage_ReturnsConflict` |
| G22 | Out-of-range temperature flags the order once | Assigned `R`; order `PickedUp` | POST temperature `9` twice with different reading ids | Order flagged; flag time unchanged; one `order.sample_flagged` event | Existing .NET | `ReportTemperature_OutOfRange_FlagsOrderOnceAndStaysFlagged` |
| G23 | Rejecting a sample without a reason is refused | Flagged order; `H` | POST sample decision `Rejected` without reason | 400 `REJECT_REASON_REQUIRED` | API | `DecideSample_RejectWithoutReason_ReturnsBadRequest` |
| G24 | Deciding an unflagged sample is refused | Unflagged order; `H` | POST sample decision `Accepted` | 409 `SAMPLE_NOT_FLAGGED` | API | `DecideSample_UnflaggedOrder_ReturnsConflict` |
| G25 | A different second sample decision is refused | Flagged order; decision already `Accepted` | POST `Rejected` with reason | 409 `SAMPLE_DECISION_ALREADY_MADE`; first decision preserved | API | `DecideSample_DifferentSecondDecision_ReturnsConflict` |

G03, G16, and G17 are rejected by the request model before the service runs, so they return the framework validation response. G07, G18, and G22 stay `Existing .NET` because the live API cannot assign an unapproved rider, expose a reading row count, or expose outbox event counts.

## H - Notifications (15)

Suggested spec: `e2e/h-notifications.spec.ts` (Chromium only, 14 live E2E cases).

Status: Complete. All 14 live cases passed in one full H run on the Neon pooler connection. H03 stays `Existing .NET` only.

| ID | Case | Setup | Action | Expected | Type | Existing .NET |
| --- | --- | --- | --- | --- | --- | --- |
| H01 | Notification list requires authentication | No token | GET notifications | 401 | API | `AuthorizationMatrixTests.NotificationEndpoints_Unauthenticated_ReturnUnauthorized` |
| H02 | Admin cannot use hospital notifications | `A` token | GET notifications | 403 | API | `AuthorizationMatrixTests.NotificationEndpoints_AdminRole_ReturnForbidden` |
| H03 | Unregistered rider cannot read notifications | Keycloak rider with no rider row | GET notifications | 403 | API | `NotificationAdversarialTests.Get_RiderNotRegistered_ReturnsForbidden` |
| H04 | Notification page below 1 is rejected | `H` token | GET notifications with `page=0` | 400 validation problem | API | `Get_PageZero_ReturnsValidationError` |
| H05 | Notification page size above 100 is rejected | `H` token | GET notifications with `pageSize=101` | 400 validation problem | API | `Get_PageSizeAboveMax_ReturnsValidationError` |
| H06 | Notification page beyond range is empty | `H` token | GET notifications with a very large page | 200; empty `items`; unread count still returned | API | `Get_PageBeyondRange_ReturnsEmptyItems` |
| H07 | Unread-only hides read notifications | `H` with one read and one unread | GET notifications with `unreadOnly=true` | Only unread item returned | API | `Get_UnreadOnly_FiltersReadNotifications` |
| H08 | Notifications use stable newest-first order | `H` with notifications sharing timestamps | GET notifications | Newest first; id tiebreaker; no skipped or repeated rows across pages | API | None |
| H09 | Marking an unknown notification read is not found | `H` token | POST random notification id read | 404 | API | `MarkRead_NotFound_ReturnsNotFound` |
| H10 | Marking another recipient's notification read is not found | Two recipients with notifications | `H` marks `R` notification read | 404; rider notification stays unread | API | `MarkRead_OtherRecipient_ReturnsNotFound` |
| H11 | Marking an already-read notification is idempotent | `H` read notification | POST read twice | Both 204; unread count unchanged after first | API | `MarkRead_AlreadyRead_IsIdempotent` |
| H12 | Mark-all-read does not touch another recipient | `H` and `R` each have unread | `H` marks all read | `H` unread count 0; `R` unread count unchanged | API | `MarkAllRead_DoesNotTouchOtherRecipient` |
| H13 | Mark-all-read is idempotent | `H` no unread notifications | POST read-all twice | Both 204; no error | API | None |
| H14 | Browser shows notification load failure safely | Mock notification list as 500 | Open `/app/notifications` | `Could not load notifications`; no stack trace | Browser mock | None |
| H15 | Browser keeps the list when marking one notification read fails | Mock list success; mock read as 500 | Click a notification's mark-read action | `Could not update notifications`; list remains visible | Browser mock | None |

## I - Routing and map (15)

Suggested spec: `e2e/i-routing.spec.ts` (Chromium only, 14 live E2E cases).

Fault cases here need a controllable API route or dedicated fault fixture. Do not rely on the public OpenRouteService being down. The I spec runs a local fake routing upstream so I10-I14 are controlled.

Status: Complete. All 14 live cases passed in one full I run against the local fake upstream. I09 stays `Existing .NET` only.

| ID | Case | Setup | Action | Expected | Type | Existing .NET |
| --- | --- | --- | --- | --- | --- | --- |
| I01 | Route lookup requires authentication | No token | GET driving route with valid points | 401 | API | None |
| I02 | Rider cannot request a driving route | `R` token | GET driving route with valid points | 403 | API | None |
| I03 | Route lookup without a query value is rejected | `H` token | GET route with missing `fromLatitude` | 400 validation problem | API | None |
| I04 | Route latitude above 90 is rejected | `H` token | GET route with `fromLatitude=90.1` | 400 validation problem | API | None |
| I05 | Route latitude below -90 is rejected | `H` token | GET route with `toLatitude=-90.1` | 400 validation problem | API | None |
| I06 | Route longitude above 180 is rejected | `H` token | GET route with `fromLongitude=180.1` | 400 validation problem | API | None |
| I07 | Route longitude below -180 is rejected | `H` token | GET route with `toLongitude=-180.1` | 400 validation problem | API | None |
| I08 | Non-numeric route coordinate is rejected | `H` token | GET route with `fromLatitude=abc` | 400 validation problem | API | None |
| I09 | Missing routing key returns not configured | API started without routing key | GET driving route | 503 `ROUTE_NOT_CONFIGURED` | API fault | `RouteServiceTests.GetDrivingRouteAsync_ThrowsServiceUnavailable_WhenKeyIsMissing` |
| I10 | Upstream rejecting the key is unavailable | Fault fixture returns 401 | GET driving route | 503 `ROUTE_UNAVAILABLE`; no upstream body leaked | API fault | `RouteServiceTests.GetDrivingRouteAsync_ThrowsServiceUnavailable_WhenUpstreamRejectsKey` |
| I11 | Upstream timeout is unavailable | Fault fixture delays beyond configured timeout | GET driving route | 503 `ROUTE_UNAVAILABLE` | API fault | None |
| I12 | Upstream invalid JSON is unavailable | Fault fixture returns malformed JSON | GET driving route | 503 `ROUTE_UNAVAILABLE` | API fault | `RouteServiceTests.GetDrivingRouteAsync_ThrowsServiceUnavailable_WhenJsonIsInvalid` |
| I13 | Upstream route with one point is unavailable | Fault fixture returns one coordinate | GET driving route | 503 `ROUTE_UNAVAILABLE` | API fault | `RouteServiceTests.GetDrivingRouteAsync_ThrowsServiceUnavailable_WhenRouteHasTooFewPoints` |
| I14 | Upstream negative distance is unavailable | Fault fixture returns negative distance | GET driving route | 503 `ROUTE_UNAVAILABLE` | API fault | None |
| I15 | Map falls back to a straight line when road routing fails | Mock route response as 503 | Open an order detail with sites | Map still renders; distance says `Direct distance`; no page crash | Browser mock | None |

## J - Rider and dispatch (15)

Suggested spec: `e2e/j-rider-dispatch.spec.ts`.

Status: Complete. All 11 live cases passed in one full J run. J03, J04, J14, and J15 stay `Existing .NET` only. J04 is .NET-only because a pending rider cannot log in before approval. J07 now uses a query model so page-size validation works.

| ID | Case | Setup | Action | Expected | Type | Existing .NET |
| --- | --- | --- | --- | --- | --- | --- |
| J01 | Rider profile requires authentication | No token | GET `/api/v1/riders/me` | 401 | API | `AuthorizationMatrixTests.RiderEndpoints_Unauthenticated_ReturnUnauthorized` |
| J02 | Hospital cannot read rider profile | `H` token | GET `/api/v1/riders/me` | 403 | API | `AuthorizationMatrixTests.RiderEndpoints_WrongRole_ReturnForbidden` |
| J03 | Unregistered rider profile is forbidden | Keycloak rider with no rider row | GET `/api/v1/riders/me` | 403 | API | `RiderAdversarialTests.GetMe_RiderNotRegistered_ReturnsForbidden` |
| J04 | Unapproved rider cannot read history | Pending rider fixture | GET rider history | 403 | API | `History_RiderNotRegistered_ReturnsForbidden` and approval path |
| J05 | Rider history rejects a non-finished status | `R` token | GET history with `status=Accepted` | 400 `INVALID_HISTORY_STATUS` | API | `RiderAdversarialTests.History_InvalidStatus_ReturnsBadRequest` |
| J06 | Rider history rejects from after to | `R` token | GET history with reversed dates | 400 `INVALID_DATE_RANGE` | API | `RiderAdversarialTests.History_FromAfterTo_ReturnsBadRequest` |
| J07 | Rider history page size above 100 is rejected | `R` token | GET history with `pageSize=101` | 400 validation problem | API | `RiderAdversarialTests.History_PageSizeAboveMax_ReturnsValidationError` |
| J08 | Availability without its boolean is rejected | `R` token | PUT availability `{}` | 400 validation problem | API | `Availability_MissingField_ReturnsValidationError` |
| J09 | Location with no active order is refused | Approved `R` with no active order | PUT rider location | 409 `NO_ACTIVE_ORDER` | API | `Location_NoActiveOrder_ReturnsConflict` |
| J10 | Rider location latitude out of range is rejected | `R` token | PUT location with latitude `91` | 400 validation problem | API | `Location_InvalidLatitude_ReturnsValidationError` |
| J11 | Rider location longitude out of range is rejected | `R` token | PUT location with longitude `-181` | 400 validation problem | API | `Location_InvalidLongitude_ReturnsValidationError` |
| J12 | Current offer returns no content when none is open | Approved `R` with no offer | GET `/api/v1/offers/current` | 204; empty body | API | `DispatchAdversarialTests.Current_NoOpenOffer_ReturnsNoContent` |
| J13 | Accepting an unknown offer is not found | `R` token | POST random offer id accept | 404 `OFFER_NOT_FOUND` | API | `Accept_OfferNotFound_ReturnsNotFound` |
| J14 | Accepting another rider's offer is not found | Offer belongs to another rider | `R` accepts it | 404 `OFFER_NOT_FOUND`; offer unchanged | API | `Accept_OfferBelongsToAnotherRider_ReturnsNotFound` |
| J15 | Accepting an expired offer is refused | Expired open offer for `R` | POST accept | 409 `OFFER_EXPIRED`; order not assigned | API | `Accept_ExpiredOffer_ReturnsConflict` |

## K - Admin (10)

Spec: `e2e/k-admin.spec.ts`.

Status: Complete. Last run: Chromium only, 10 passed in 20.8s. K07 accepts either `VALIDATION_FAILED` or `REJECTION_REASON_REQUIRED`. Cleanup rejects the pending rider and sets the approved rider unavailable; rider rows remain because there is no delete endpoint.

| ID | Case | Setup | Action | Expected | Type | Existing .NET |
| --- | --- | --- | --- | --- | --- | --- |
| K01 | Admin rider list requires authentication | No token | GET `/api/v1/admin/riders` | 401 | API | `AuthorizationMatrixTests.AdminEndpoints_Unauthenticated_ReturnUnauthorized` |
| K02 | Hospital cannot use admin rider list | `H` token | GET `/api/v1/admin/riders` | 403 | API | `AuthorizationMatrixTests.AdminEndpoints_WrongRole_ReturnForbidden` |
| K03 | Unknown rider status filter is rejected | `A` token | GET admin riders with `status=lost` | 400 `INVALID_RIDER_STATUS` | API | `AdminAdversarialTests.GetRiders_InvalidStatus_ReturnsBadRequest` |
| K04 | Invalid rider cursor is rejected | `A` token | GET admin riders with malformed cursor | 400 `INVALID_CURSOR` | API | `AdminAdversarialTests.GetRiders_InvalidCursor_ReturnsBadRequest` |
| K05 | Unknown rider id is not found | `A` token | GET random rider id | 404 `RIDER_NOT_FOUND` | API | `AdminAdversarialTests.GetRider_NotFound_ReturnsNotFound` |
| K06 | Approving an unknown rider is not found | `A` token | POST random rider id approve | 404 `RIDER_NOT_FOUND` | API | `AdminAdversarialTests.ApproveRider_NotFound_ReturnsNotFound` |
| K07 | Rejecting without a reason is refused | Pending rider fixture | POST reject with blank reason | 400 `REJECTION_REASON_REQUIRED` or validation problem | API | `RejectRider_MissingReason_ReturnsValidationError` |
| K08 | Rejecting an approved rider is refused | Approved rider fixture | POST reject with reason | 409 `RIDER_APPROVAL_STATE_INVALID`; rider stays approved | API | `AdminAdversarialTests.RejectRider_ApprovedRider_ReturnsConflict` |
| K09 | Cancellation rule percent above 100 is rejected | `A` token | POST rule with before-pickup percent `100.01` | 400 validation problem; no rule created | API | `CreateCancellationRule_PercentAbove100_ReturnsValidationError` |
| K10 | Audit actor-type filter rejects an unknown value | `A` token | GET audit with `actorType=visitor` | 400 `INVALID_ACTOR_TYPE` | API | `AdminAdversarialTests.GetAudit_InvalidActorType_ReturnsBadRequest` |
