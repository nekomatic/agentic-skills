# Examples

Curated `.NET 8--10` (`C# 12--14`) source skeletons that show how the patterns
from `references/` fit together in practice. Each folder is a **focused subset of
source files** for one engineering scenario -- not a standalone buildable project
or solution. Project files (`.csproj`), `Directory.Packages.props`, and host
bootstrapping are intentionally omitted; copy the files into a `.NET 8/9/10`
project configured with Central Package Management and `<Nullable>enable</Nullable>`.

All examples are original MIT illustrations adhering to `internal sealed`
defaults, immutable DTOs, explicit `CancellationToken` propagation,
`StringComparison.Ordinal*`, `CultureInfo.InvariantCulture` on wire formats, and
zero `null!`/`default!`/`!.` suppressions.

| Folder | Pairs with reference |
| --- | --- |
| `functional_dunet_erroror/` | `references/02_functional_core_erroror_dunet.md` |
| `vogen_mapperly_hybridcache/` | `references/04_parse_dont_validate_vogen_mapperly.md` and `references/01_modern_bcl_linq_and_hybridcache.md` |
| `fluentvalidation_mediatr_pipeline/` | `references/05_validation_fluentvalidation_validot_guards.md` and `references/06_di_keyed_scrutor_puredi_and_mediatr.md` |
| `nodatime_timeprovider_i18n/` | `references/07_nodatime_timeprovider_and_globalization.md` |

Read each folder top-to-bottom alongside its matching reference. The reference
explains *why*; the example shows *how the pieces wire together*.

Namespaces use `Example.<Feature>` for clarity. Adjust them to match your
application root namespace when copying.
