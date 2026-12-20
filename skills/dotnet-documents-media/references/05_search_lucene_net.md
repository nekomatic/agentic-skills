# Embedded Full-Text Search with `Lucene.Net` (.NET 8--10)

## Contents

- [1. Indexing & Field Selection](#1-indexing--field-selection)
- [2. Near-Real-Time Search with `SearcherManager`](#2-near-real-time-search-with-searchermanager)
- [3. Query Bounds & DoS Prevention](#3-query-bounds--dos-prevention)
- [4. Analyzer Selection & Shutdown Checklist](#4-analyzer-selection--shutdown-checklist)

## 1. Indexing & Field Selection

`Lucene.Net` (`Apache-2.0`, Lucene 4.8 API) provides embedded, in-process
full-text search with zero external server dependency.

- Use `StringField` for exact-match identifiers (IDs, categories, tags).
- Use `TextField` for tokenized full-text searchable fields (titles, bodies).
- Mark `Field.Store.YES` **only** on fields returned in search snippets; use
  `Field.Store.NO` for filter/sort-only fields to shrink index size.
- Call `writer.Commit()` after batches rather than after every document.

## 2. Near-Real-Time Search with `SearcherManager`

Use `SearcherManager` instead of manually reopening `DirectoryReader` on every
query. Always wrap `Acquire()` / `Release()` inside `try/finally`.

```csharp
using Lucene.Net.Analysis.Standard;
using Lucene.Net.Documents;
using Lucene.Net.Index;
using Lucene.Net.Search;
using Lucene.Net.Store;
using Lucene.Net.Util;

internal sealed class BoundedSearchIndex : IDisposable
{
    private const LuceneVersion Version = LuceneVersion.LUCENE_48;
    private const int MaxTopN = 500;
    private readonly FSDirectory _directory;
    private readonly StandardAnalyzer _analyzer;
    private readonly IndexWriter _writer;
    private readonly SearcherManager _searcherManager;

    internal BoundedSearchIndex(string indexPath)
    {
        _directory = FSDirectory.Open(indexPath);
        _analyzer = new StandardAnalyzer(Version);
        var config = new IndexWriterConfig(Version, _analyzer)
        {
            OpenMode = OpenMode.CREATE_OR_APPEND
        };
        _writer = new IndexWriter(_directory, config);
        _searcherManager = new SearcherManager(_writer, applyAllDeletes: true, searcherFactory: null);
    }

    internal void Upsert(string id, string title, string body)
    {
        var doc = new Document
        {
            new StringField("id", id, Field.Store.YES),
            new TextField("title", title, Field.Store.YES),
            new TextField("body", body, Field.Store.NO)
        };
        _writer.UpdateDocument(new Term("id", id), doc);
    }

    internal void CommitAndRefresh()
    {
        _writer.Commit();
        _searcherManager.MaybeRefresh();
    }

    internal IReadOnlyList<string> SearchIds(string term, int limit)
    {
        int bounded = Math.Clamp(limit, 1, MaxTopN);
        var query = new TermQuery(new Term("title", term.ToLowerInvariant()));

        IndexSearcher searcher = _searcherManager.Acquire();
        try
        {
            TopDocs hits = searcher.Search(query, bounded);
            var ids = new List<string>(hits.ScoreDocs.Length);
            foreach (ScoreDoc scoreDoc in hits.ScoreDocs)
            {
                ids.Add(searcher.Doc(scoreDoc.Doc).Get("id"));
            }

            return ids;
        }
        finally
        {
            _searcherManager.Release(searcher);
        }
    }

    public void Dispose()
    {
        _searcherManager.Dispose();
        _writer.Dispose();
        _analyzer.Dispose();
        _directory.Dispose();
    }
}
```

## 3. Query Bounds & DoS Prevention

- Enforce maximum query string length (e.g. `<= 256` chars) before passing
  user input to `QueryParser` / `MultiFieldQueryParser`.
- Disable leading wildcards (`parser.AllowLeadingWildcard = false`) to prevent
  full-term-dictionary scans.
- Clamp `pageSize` and `topN` (`<= 500`); use `SearchAfter` for deep paging.
- Limit `FuzzyQuery` max edit distance to `1` or `2` and reject very short terms.
- Sanitize or escape untrusted query syntax (`QueryParserBase.Escape(...)`).

## 4. Analyzer Selection & Shutdown Checklist

| Analyzer | Behavior | Best For |
| --- | --- | --- |
| `StandardAnalyzer` | Tokenize, lowercase, stop words | General prose |
| `WhitespaceAnalyzer` | Split on whitespace only | Codes / tokens |
| `KeywordAnalyzer` | Single unsplit token | Exact IDs / SKUs |

- `[+]` Dispose in reverse dependency order: `SearcherManager` -> `IndexWriter` -> `Analyzer` -> `FSDirectory`.
- `[+]` Never share one `IndexWriter` across multiple OS processes pointing at the same folder.
