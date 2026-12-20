# Common IntelliJ Plugin Task Playbooks

These decision sketches show which references in `references/` to combine for recurring plugin tasks.

## "Add a new feature triggered by a menu item or shortcut"
1. Define an `AnAction` subclass -- see `02_runtime_actions.md`.
2. Register it under `<actions>` in `plugin.xml` -- see `01_core_plugin_xml.md`.
3. Make `update` cheap; declare `getActionUpdateThread` -- see `02_runtime_actions.md`.
4. Long work goes through `04_threading_background_work_progress.md` or `04_threading_coroutines_2024.md`.

## "Add support for a new language"
1. Start with `07_language_pipeline.md`, then walk the step-specific language references in order: `07_language_file_type.md`, `07_language_lexer_jflex.md`, `07_language_grammar_kit_bnf.md`, `07_language_parser_definition_psi_file.md`, `07_language_syntax_highlighting.md`, `07_language_annotator.md`, `07_language_completion.md`, and `07_language_references_resolution.md`.
2. For search/refactoring/docs, add `07_language_find_usages_provider.md`, `06_code_insight_documentation_target_api.md`, or `06_code_insight_refactoring_documentation_structure.md`.
3. For navigation/insights, add `06_code_insight_line_markers.md`, `06_code_insight_folding.md`, `06_code_insight_formatter_commenter.md`, `06_code_insight_inspections_intentions_quick_fixes.md`, `07_language_postfix_templates.md`, or `06_code_insight_surround_with.md`.
4. Compare the implementation against `examples/simple_language_plugin/`.

## "Add a tool window with a settings page"
1. Tool window surface: `08_ui_tool_windows.md`.
2. State persistence: `02_runtime_services.md` and `08_ui_settings_persistent_state.md`.
3. Settings page: `08_ui_settings_configurable.md`.
4. Panel construction: `08_ui_kotlin_ui_dsl.md`.

## "Migrate threading from `Thread`/`ExecutorService`/`Task.Backgroundable` to coroutines"
Read `04_threading_thread_to_coroutine_migration.md` first. Add `04_threading_coroutines_2024.md` for API details, `02_runtime_services.md` for injected `CoroutineScope`, and `04_threading_background_work_progress.md` when replacing progress indicators.

## "Migrate a legacy `ApplicationComponent`/`ProjectComponent` to a modern shape"
Read `02_runtime_legacy_component_migration.md` first. Add `02_runtime_services.md`, `02_runtime_listeners_message_bus.md`, `09_project_lifecycle.md`, and `02_runtime_deprecated_api_migrations.md` as needed.

## "Picking a UI surface for a new feature"
Read `08_ui_surface_selection.md` first. Then route to `08_ui_kotlin_ui_dsl.md`, `08_ui_tool_windows.md`, `08_ui_dialogs.md`, `08_ui_tables.md`, `08_ui_choosers.md`, `08_ui_status_bar_widgets.md`, `08_ui_notifications.md`, or `08_ui_data_context.md` based on the chosen surface.

## "A registered extension does nothing in the running IDE"
Read `01_core_extension_diagnostics.md`. Add `01_core_plugin_xml.md`, `01_core_dependencies.md`, or `01_core_extensions.md` if the diagnosis points to descriptor, dependency, or EP spelling issues.

## "A code-insight feature does nothing in production"
Read the provider-specific reference first -- for example `06_code_insight_folding.md`, `06_code_insight_line_markers.md`, `07_language_annotator.md`, `07_language_completion.md`, `07_language_inline_completion.md`, or `06_code_insight_inspections_intentions_quick_fixes.md`. Then read `06_code_insight_diagnostics.md` for cross-cutting checks.

## "React to typing, Enter, Backspace, or editor actions"
Read `02_runtime_typed_handlers_editor_actions.md` first. Add `06_code_insight_editor_model.md`, `05_file_model_documents.md`, and `04_threading_read_write_actions.md` if the handler changes text or caret state.

## "Add gray inline suggestions or an inline completion provider"
Read `07_language_inline_completion.md` first. Add `06_code_insight_editor_model.md`, `05_file_model_documents.md`, and `04_threading_coroutines_2024.md` if the provider needs editor state, document reads, debouncing, or cancellable background work.

## "Work on Next Edit Suggestions"
Read `07_language_next_edit_suggestions.md` first. Route third-party implementable suggestion sources through `07_language_inline_completion.md`.

## "Make a plugin Remote Development-ready"
Read `01_core_split_mode_remote_development.md` first. Add `08_ui_tool_windows.md`, `08_ui_dialogs.md`, `02_runtime_typed_handlers_editor_actions.md`, or `06_code_insight_file_editor_provider.md` for frontend UI or latency-sensitive editing.

## "Add a custom editor, preview, or embedded browser"
Read `06_code_insight_file_editor_provider.md` first for editor tabs. Add `08_ui_jcef_embedded_browser.md` only when the custom editor or tool window genuinely needs browser rendering.
