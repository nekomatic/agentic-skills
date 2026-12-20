# Markdown-Embedded HTML Wireframe Examples

Two minimal patterns for embedding framework-agnostic UI wireframes inside
Markdown specifications. Remember the CommonMark HTML block rule: **no blank
lines** inside the raw `<section>` block.

## Pattern A: Rich Preview (with `wireframe.css`)

```html
<section data-view="JobConsole" data-layout="col">
  <div data-layout="row" data-align="between">
    <button type="button">Start</button>
    <input type="text" placeholder="Filter jobs..." class="elastic">
    <button type="button">Stop</button>
  </div>
  <div data-layout="row" data-valign="stretch" class="elastic">
    <article data-component="JobList" class="fixed" style="width: 220px;" data-layout="col">
      <fieldset><legend>Queue</legend><select size="4" class="elastic"><option>Job 101</option><option>Job 102</option></select></fieldset>
    </article>
    <article data-component="JobStatus" class="elastic" data-layout="col">
      <fieldset class="elastic"><legend>Progress</legend><output>RUNNING</output><progress value="65" max="100"></progress></fieldset>
    </article>
  </div>
</section>
```

## Pattern B: Strict Sanitized Markdown (Zero-CSS Table Fallback)

<table width="100%" border="1">
  <tr>
    <td width="220" valign="top"><b>[COMPONENT: JobList]</b><br>Queue: Job 101, Job 102</td>
    <td valign="top"><b>[COMPONENT: JobStatus]</b><br>Status: RUNNING (65%)</td>
  </tr>
</table>
