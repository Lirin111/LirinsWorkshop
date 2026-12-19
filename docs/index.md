# The online mod list (index.json)

GitHub allows only 60 API requests per hour from one address without a login. To keep Lirin's Workshop fast and within that limit, a workflow builds one file with everything the app needs, and the app downloads only that file.

## How it works

- The workflow .github/workflows/index.yml runs every hour, when started by hand, and after changes to catalog/mods.json or the index builder.
- It runs tools/IndexBuilder with the workflow's own GITHUB_TOKEN. The builder reads every public repository of Lirin111 with paging, their releases (with each file's size, address and sha256 digest), and their workshop.json; it merges catalog/mods.json; it resolves the Hades II Thunderstore packages; it adds the MelonLoader releases the recipes need. Files that GitHub or Thunderstore publish without a sha256 are downloaded once and hashed.
- The result is committed as index.json to the branch named index, only when something changed, and at least once every 7 days.
- The app reads https://raw.githubusercontent.com/Lirin111/LirinsWorkshop/index/index.json with an ETag and a 10 second timeout.
- If that file cannot be read or is older than 24 hours, the app asks the GitHub API directly (about 20 requests), respects the rate limit headers, and saves the result. If that fails too, it uses its saved copy, and on the very first start without internet the copy built into the app.

## Safety rules of the builder

- If one repository fails, its previous data is kept and the others continue.
- An empty index, or one with fewer than three quarters of the previous mods, is never published; the run fails instead and the old index stays.
- Broken recipes in catalog/mods.json stop the run. Broken workshop.json files are reported as warnings and that mod is shown for manual installation.

## When the hourly run stops

GitHub switches off scheduled workflows in a public repository after 60 days without activity. To switch it on again:

1. Open https://github.com/Lirin111/LirinsWorkshop/actions
2. Choose the workflow "Index" in the list of workflows.
3. Choose the button "Enable workflow".
4. To refresh at once, choose "Run workflow", then confirm with "Run workflow".

With gh on the command line: gh workflow enable index.yml --repo Lirin111/LirinsWorkshop, then gh workflow run index.yml --repo Lirin111/LirinsWorkshop

Even while the workflow is switched off, the app keeps working: after 24 hours it asks the GitHub API directly.
