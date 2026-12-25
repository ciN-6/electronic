# Core

The private side of `core`. No other mod sees it.

**Goes here**

- The mod's class, alone at the root: it registers what the five folders bring.
- Everything else goes into `Parts`, `Panels`, `Rules`, `Techs` or `Validations`.

**Does not go here**

- Any other type at the root, or a sixth folder.
- A reference from one of the five folders to another: they go through the host, `Core.Contract` or ids.
