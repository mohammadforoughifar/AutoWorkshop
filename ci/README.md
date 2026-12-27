# CI definition (pending activation)

`build-test.yml` is the GitHub Actions workflow (restore + build + test on .NET 8).

It lives in `ci/` instead of `.github/workflows/` because the automation token
used by the agent has no `workflows` permission on GitHub (push, REST and
GraphQL creation of workflow files are all rejected with 403). The repository
owner activates it with a one-time move:

```bash
mkdir -p .github/workflows
git mv ci/build-test.yml .github/workflows/build-test.yml
git commit -m "Activate CI workflow"
git push
```

Or via the GitHub web UI on branch `arena/b314d6d5-autoworkshop`:
Add file → Create new file → `.github/workflows/build-test.yml` → paste the
contents of `ci/build-test.yml` → Commit. GitHub Actions then runs build+test
automatically on every push/PR.
