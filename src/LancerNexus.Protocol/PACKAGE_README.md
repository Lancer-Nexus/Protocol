# LancerNexus.Protocol

Versioned MessagePack contracts shared by Lancer Nexus services and game
clients. Wire contracts use explicit keys and append-only message identifiers.

This package defines message shape and structural validation only. It does not
authenticate peers, authorize actions, issue tokens, or persist service state.
Consumers must enforce those policies at their service boundary.

The `LancerNexus.Cluster` package depends on the matching Protocol package
version. Keep producer and consumer package versions pinned and update protocol
contracts before integrating new service behavior.

The Guild and Alliance V1 contracts define typed, idempotent operations,
selected-character membership, roster and invitation summaries. Gateway
authenticates sessions, authorizes the selected character's guild role,
enforces one guild per character and one alliance per guild, and persists
operation outcomes with membership changes. The contracts do not define chat
history or Redis authority.

`AgentHeartbeat.IsValid()` and `InstanceHeartbeat.IsValid()` provide bounded structural validation for identifiers, capabilities, capacity and owned systems. The instance validator also checks an optional private QUIC peer endpoint. Consumers still authenticate the sender, negotiate protocol versions and enforce freshness and sequence replay rules.

`TransferStartRequest` and `TransferPrepareRequest` have shared structural and two-minute UTC-expiry validation. Empty target instance remains valid for placement by system. Validation does not authorize identities or replace service-owned replay and recovery state.
