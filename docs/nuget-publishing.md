# Publishing Woody to NuGet

**English** · [Português (Brasil)](nuget-publishing.pt-BR.md)

Status (verified in the browser on 2026-12-16):

- `Woody` **1.0.0 was uploaded on 2026-12-16** via the nuget.org upload page (validation passed; **indexed and available for restore**, verified via the flat-container API on 2026-12-16). Package page: https://www.nuget.org/packages/Woody
- The sibling package `WafSight` (same account `rodrigoramosrs`) is live on nuget.org, published by CI with OIDC trusted publishing - this setup mirrors it.
- The package itself is ready: metadata (license expression MIT, README, tags, repository), `dotnet pack` verified, symbols package generated.

## What is already configured in this repo

- `.github/workflows/publish-nuget.yml` runs on push to `main` (or manually via `workflow_dispatch`): it packs `src/Woody/Woody.csproj`, exchanges a short-lived OIDC token for a temporary NuGet API key (`NuGet/login@v1`, `id-token: write` permission, user from the `NUGET_USER` repo variable = `rodrigoramosrs`), pushes to nuget.org and to GitHub Packages (`--skip-duplicate`).
- No long-lived API key is stored anywhere.
- Trusted Publishing policy created on nuget.org on 2026-12-16 (owner `rodrigoramosrs`, repository `woody`, workflow `publish-nuget.yml`, glob `*`, push-new-packages scope). It starts in a 7-day activation window and becomes permanent after the first successful CI publish - use the "Activate for 7 days" button on the Trusted Publishing page if the window expires before that.

## Remaining manual steps (account side, one time)

### 1. GitHub Billing & plans

Until the account spending limit / payment method is sorted, GitHub Actions jobs do not start at all. The failure annotation reads: "The job was not started because recent account payments have failed or your spending limit needs to be increased." Fix it in GitHub Settings -> Billing and plans, then re-run the workflow.

### 2. Trusted Publishing policy on nuget.org

1. Open https://www.nuget.org and sign in (Sign in with Microsoft).
2. Click your username (top right) and choose **Trusted Publishing**.
3. Add a new policy with exactly these values:
   - **Repository Owner:** `rodrigoramosrs`
   - **Repository:** `woody`
   - **Workflow File:** `publish-nuget.yml` (file name only, without the `.github/workflows/` path)
   - **Environment:** leave empty (the workflow does not use GitHub environments)
4. Owner of the policy: yourself (`rodrigoramosrs`).

Private-repo note: a policy created for a private GitHub repository starts **temporarily active for 7 days**. Publish once within that window and it becomes permanently active; if the window expires, just restart it from the same page.

### 3. Trigger the first publish

Push to `main`, or run manually:

```bash
gh workflow run publish-nuget.yml -R rodrigoramosrs/woody
```

### 4. Verify

- Package page: `https://www.nuget.org/packages/Woody`
- Install in a test project: `dotnet add package Woody`

## GitHub Packages feed

The same workflow also pushes to `https://nuget.pkg.github.com/rodrigoramosrs/index.json`. Consuming from that feed requires a GitHub PAT with `read:packages`:

```xml
<packageSources>
  <add key="github" value="https://nuget.pkg.github.com/rodrigoramosrs/index.json" />
</packageSources>
<packageSourceCredentials>
  <github>
    <add key="Username" value="rodrigoramosrs" />
    <add key="ClearTextPassword" value="%GITHUB_PAT%" />
  </github>
</packageSourceCredentials>
```

Set the `GITHUB_PAT` environment variable locally; never commit the token itself.

## New releases

Bump `<Version>` in `src/Woody/Woody.csproj`, `src/Woody.Cli/Woody.Cli.csproj` and `src/Woody.Mcp/Woody.Mcp.csproj`, then push to `main`. `--skip-duplicate` makes package re-runs safe. After both package feeds succeed, the same workflow builds the platform artifacts and creates or updates the GitHub release. If that release already exists, its build is skipped; use manual dispatch with `force_release=true` to rebuild its assets.

Reference: https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing
