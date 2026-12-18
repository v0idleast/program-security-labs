# Security documentation

| Document | For | Question it answers |
|---|---|---|
| [Security policy](SECURITY_POLICY.md) | Developer, reviewer, operator | Which rules must be followed, and how is each one checked? |
| [Privacy policy](PRIVACY_POLICY.md) | Every user | Which data are stored, why, who sees them and how long are they kept? |
| [Threat model](THREAT_MODEL.md) | Developer, reviewer | What can go wrong in this system, what already prevents it, what has to be built? |
| [Access control](ACCESS_CONTROL.md) | Developer, reviewer, operator | How are people recognised, how do they prove who they are, and what may they do? |
| [Cryptography](CRYPTOGRAPHY.md) | Developer, reviewer, operator | What is encrypted, when, with which key, and how are keys replaced? |

The implemented protections are described in the [architecture](../architecture.md#security-boundaries-and-data-isolation), the tests of them in
the [hardening report](../hardening-report.md).
