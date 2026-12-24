# Release requests

One file per release, named after its tag (`scribe-v1.0.14`), holding its title on the first line
(`Scribe 1.0.14`). Pushing it to `main` makes the "Publish" workflow tag that commit, create the release with the
plugin's changelog section as notes, build and attach the zip, and add the version to the catalog.

Before anything is published, the tests that ran on the plugin's latest code must have passed: if one is still going the
workflow waits, if one failed it stops there and says which.

A request is added only after the owner has said yes to that release. A tag that already exists is skipped.
