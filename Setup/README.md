# Setup files

Used by [`setup.sh`](../setup.sh) to set up the two Asset Store packages in `Assets/External/`. None of these files contains a model, texture or text from the packages.

| Path | What it is |
|---|---|
| `external-assets.tsv` | Every file we use from the packages: its GUID in the package, how it is written and its SHA-256 hash. `setup.sh` checks the result against it. |
| `project/` | Two folder `.meta` files Unity made for our project. They are not part of the packages. |
| `overrides/` | The four files of the school package we changed, so the school table and the computer use the pack's colour palette in a URP material: `1.mat` and the import settings of `1.png`, `computer.fbx` and `table3.fbx`, as Unity wrote them. |

`overrides/` can be deleted. `setup.sh` then keeps the package's own version of these four files, and only the table and the computer look different from the released game.
