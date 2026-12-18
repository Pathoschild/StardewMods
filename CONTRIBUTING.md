Thanks for contributing! This doc covers how you can help.

## Contents
* [Before you start](#before-you-start)
* [Pull request guidelines](#pull-request-guidelines)
* [AI usage guidelines](#ai-usage-guidelines)

## Before you start
Do you want to...

* **Ask for help or report a bug?**  
  Please ask on the [relevant mod page](https://www.nexusmods.com/profile/Pathoschild/mods?gameId=1303) instead, don't
  create a GitHub issue.

* **Submit a pull request?**  
  Pull requests are welcome! If you're submitting a new feature, it's best to discuss first to make sure it'll be
  accepted (feel free to come chat [on Discord](https://smapi.io/community)). Please check the guidelines below before
  you start work.

## Pull request guidelines
When submitting a pull request (PR), please apply these guidelines:

1. **[Do not submit AI-generated code](#ai-usage-guidelines).**

2. Make each PR a single cohesive intent.  
   If you want to refactor or contribute multiple separate changes, submit a separate PR for each step. That makes it
   much easier to review and release changes, and reduces the chance your PR gets stuck in review limbo.

3. Concisely describe the changes in the PR title and body.
   * The PR title is usually a single phrase in imperative form, like "Update translations for Central Station".
   * The PR body has any other info relevant to understand the changes (e.g. what you changed, why, and how you tested
     the changes).

Once it's accepted, the PR will usually be squashed into one commit (based on the PR title and description). You can
freely make changes in the PR branch before that; the merged commit will only have the final result.

## AI usage guidelines
Unfortunately **PRs containing AI-generated code or content can't be accepted**, because:

* These mods are released on platforms which require AI disclosure (like Nexus Mods). The mods don't contain any
  AI-generated content currently, so accepting AI content would require changing the disclosures on those platforms.
* These mods are released under an open-source license. The legality of licensing AI-generated content is still
  unproven.

You can use AI as a tool during development, but what you submit must be your own work:
* You must review and rewrite any AI output until it's effectively your own code. A PR which submits AI output as-is
  (even if you reviewed it) can't be accepted.
* You're fully responsible for understanding and testing all code you contribute. Don't contribute code you don't
  understand, machine translations for a language you don't speak, etc.
* Don't include `Co-authored-by` trailers which mention an AI, since AI-generated contributions aren't accepted.
