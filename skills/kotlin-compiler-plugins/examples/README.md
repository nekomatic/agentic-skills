# Examples

Original minimal skeletons demonstrating Kotlin K2 compiler plugin registration
(CommandLineProcessor, CompilerPluginRegistrar, FIR, IR, and Gradle support plugin)
plus KMP Tuple utility usage. These folders are illustrative source subsets and are
never compiled or executed inside this repository.

| Folder | Pairs with reference |
| --- | --- |
| `k2_fir_ir_plugin/` | `references/03_setup_pipeline/plugin-registration.md` and `references/03_setup_pipeline/gradle-plugin-impl.md` |
| `tuple_usage/` | `references/04_tuple_generator/usage-guide.md` |

Package names use `com.example.<feature>`. Align `pluginId`, compiler API signatures,
and Kotlin version coordinates with your target project.
