# AGENTS.md – Lancer Nexus Protocol

## Mission

Maintain stable, explicit and interoperable contracts for the cluster.

## MVP architecture baseline

- Protocol is implemented before Gateway and Coordinator service logic and defines the versioned envelope, capability negotiation, placement and transfer contracts.
- The authoritative transfer states are `Requested -> Reserved -> Prepared -> SourceFrozen -> TargetAccepted -> Committed -> SourceReleased`; requests require idempotency, expiry, replay and recovery semantics.
- Contracts carry the identifiers needed for MySQL lease fencing, including the monotonic `lease_version`; only the committed target may persist character changes with the new version.
- Gateway owns identity, Coordinator owns placement, game instances own live simulation, and Redis is never an authoritative data source.

## Rules

- Use explicit MessagePack keys; do not rely on contractless serialization.
- Never reuse a field number for a different meaning.
- Add fields compatibly and define behavior for unknown fields.
- Version envelopes and capabilities independently from service versions.
- Include correlation, request, transfer and idempotency identifiers where required.
- Do not place passwords or long-lived private credentials in messages.
- Define timeout, retry, replay and error semantics for every state-changing operation.
- Keep protocol models free of service-specific database or UI dependencies.

## Working-model escalation

- If a task requires complex reasoning beyond the current model's reliable scope, ask the user whether switching to a stronger model is desired before continuing.
- Do not switch models silently or broaden the task because a stronger model may be useful.

## Verification

AdminQuery is a closed read-only wire contract with explicit MessagePack keys, correlation and account-scoped idempotency identifiers. Reject unknown kinds, malformed identifiers and extra chat arguments; never carry executable raw admin text. Admission identity is attested by Gateway and does not itself grant administrator rights. Repeated queries require current authorization and fresh status in the consuming service.

AdminActionRequestV1 is a separate closed, typed mutation contract. Its structural validation does not attest the actor or authorize the action: Gateway must attest identity, and the consuming service must re-check current SQL permission, scope, confirmation, presence and idempotency before dispatch. Keep action execution and durable audit in services.

Maintain golden-message tests, compatibility tests for the previous protocol version and negative tests for malformed or replayed messages.

Event-server capacity uses an idempotent reservation keyed to one event and schedule; it returns a stable reservation ID and exact instance endpoint. Release must match both event and reservation ID and remain idempotent. Consumers still enforce authenticated service identity, lifecycle phase and durable assignment/results.

## Nexus baseline system groups

The base Nexus topology uses eight game instances, one per group: BR01-BR06 (`br-01`), BW01-BW10 (`bw-01`), EW01-EW05 (`ew-01`), IW01-IW06 (`iw-01`), KU01-KU06 (`ku-01`), LI01-LI05 (`li-01`), RH01-RH05 (`rh-01`), and `mixed-01` for all remaining registered systems. System nicknames are compared case insensitively and emitted lowercase. Folder names are not always world nicknames: `fp7` contains `fp7_system`; `intro` and `miners` are asset directories, not registered worlds.
InstanceHeartbeat adds optional SystemIds at MessagePack key 10. Old ten-field messages must decode to an empty set, preserving legacy primary-SystemId routing. Do not renumber existing keys or multiply instance capacity per reported system.
InstanceHeartbeat.NpcTransferEndpoint is optional at key 11; old ten/eleven-field messages decode to null. It identifies the private QUIC listener separately from the game endpoint. Preserve explicit ports in NPC handoffs.

## NPC checkpoint boundary

- Checkpoint writes use current NPC ownership versions and separate monotonic
  checkpoint revisions. Reject duplicate/missing members, inconsistent fences,
  retired members retained in formations, and oversized encoded writes.
- Survivor snapshots, terminal retirements and MissionRuntime are an atomic write;
  partial acceptance is forbidden. Replay records bind the exact request payload.
- Validation of the wire contract does not attest current character authority.
  Consumers must arbitrate NPC and character ownership before acknowledging writes.
- Keep `npc_checkpoint_v1` disabled until durable storage, recovery and simulation
  integration exist. Restoring an acknowledged checkpoint is not proof of exact
  recovery of later, unacknowledged frames.

Agent/instance heartbeat structural checks belong in the shared Protocol contracts and must be applied before Coordinator registry mutation. Keep sender authentication, protocol-version negotiation, heartbeat freshness and replay/sequence policy in their consuming services.
