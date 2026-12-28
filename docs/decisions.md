# Decisions

**Rules live in the `Quote` class.** Its setters are private, so the only way to change a status is a method that checks the rule. The endpoints stay thin and the rules are tested without a database.

**Optimistic concurrency, not locks.** People keep a quote open for minutes, and a lock would block colleagues for that long. The client sends back the version it read; PostgreSQL's `xmin` column shows whether the row changed since. The cost is that the second person has to reload.

**The quote row is always updated.** `xmin` changes only when that row does. An edit that touched only the items would go unnoticed, so `Change` marks the quote as modified every time. A test covers this case.

**The proposal is saved before the database commit.** S3 and PostgreSQL cannot share a transaction. If the commit fails, an unused file is left behind, which is harmless because its name is fixed and it is only served for approved quotes. The opposite order could leave an approved quote with no proposal.

**`IDocumentStore` has two versions.** S3 on AWS and a folder on a developer's machine, chosen by configuration. The S3 version is tested with the real SDK against an emulator.

**The report is SQL.** Grouping and summing in the database avoids loading every quote. The list still loads its 20 quotes with items, because the total rule lives in C#.

**Tests use a real PostgreSQL.** `xmin`, identity columns and the report do not behave the same in an in-memory database.

**No NAT gateway.** Tasks have public addresses, but their security group accepts only the load balancer. It saves a fixed monthly cost. A company with stricter network rules would choose private subnets and VPC endpoints.

**Left out on purpose:** sign-in, a message queue, several environments and a component library. Each would add code without helping to show the main flow. Sign-in is the first one a real version needs.
