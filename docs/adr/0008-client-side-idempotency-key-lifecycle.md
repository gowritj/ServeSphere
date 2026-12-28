# ADR 0008 — Client-side idempotency key lifecycle

## Status

Accepted

## Context

The restaurant may receive an order even when the customer sees a timeout. For example, PostgreSQL can commit the order just before the network drops the confirmation. If the next tap sends a new key, the kitchen can receive two tickets for one meal. Disabling the button only covers taps while the app is waiting.

## Decision

The mobile app assigns a UUID to the first submission of a cart. It saves that key and the ordered cart lines together in local storage scoped to the API, tenant and branch. It waits for the write before sending `POST /orders`. A second tap during submission does nothing.

A retry sends the same key and reconstructs the same payload from the saved lines. This includes retries after a timeout, connection failure, server error or app restart. A change to the UI language or an unchanged edit does not start another attempt.

A 201 confirms creation. A 200 replay confirms the original order. Both clear the cart and its key. A real cart edit, including a note or quantity change, retires the old key. The next submission gets a new UUID, even if a later edit restores the old contents.

A 400 leaves the cart editable. A 409 for an unchanged cart must never trigger an automatic submission under a different key. The customer should check the earlier order before starting a new one.

## Consequences

The server can use its tenant-scoped unique constraint and request hash to return the original order instead of creating a duplicate. Only the server decides the final total. The client displays its integer-fils estimate until confirmation.

The request hash includes customer identity. The app reuses a stored guest token across restarts. If that token expires and the API issues a different guest identity, the same key can produce a conflict. The app surfaces that conflict rather than risking a second order. Changing a cart does not cancel any order already accepted by the restaurant.
