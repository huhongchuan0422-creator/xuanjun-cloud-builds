# Xuanjun hosted verification

Only reviewed public source and synthetic tests belong in this repository. Hosted build, extraction and verification run with read-only repository permissions. Do not add credentials, internal operations, financial data, user sessions or production access.

Use **Actions → Cloud build, extract and verify**. The first product is `project-router` on `windows-2022`. It packages the shared runtime, extracts it, checks the module, runs Edge at 390 and 1366 pixels, and uploads a seven-day candidate with its SHA-256 receipt. An artifact is temporary. Promote verified versions to a release archive before local eviction.

For other products put the reviewed cloud-only adapter under `jobs/<name>/ci.py`. Its build, unpack and test subcommands must use XJ_WORK, XJ_OUT, XJ_EXTRACT and XJ_LOG. Only final approved artifacts go in XJ_OUT. Source stays in the project repository when using workflow_call. Use the original access-controlled runner and storage for restricted products. Do not forward any secrets.
