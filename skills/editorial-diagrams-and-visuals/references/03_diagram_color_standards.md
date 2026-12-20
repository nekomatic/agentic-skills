# 03. Diagram Color Standards (Policy 1 vs. Policy 2)

## Contents

- [1. Scope Restriction Invariant](#1-scope-restriction-invariant)
- [2. Mutually Exclusive Policies](#2-mutually-exclusive-policies)
- [3. Universal Color Sets](#3-universal-color-sets)
- [4. Diagram DSL Recipes](#4-diagram-dsl-recipes)
- [5. Review & Validation Checklist](#5-review--validation-checklist)

Provides definitive rules and palettes for styling diagrams across formats supporting custom styling (Mermaid, PlantUML, Graphviz DOT, D2, LikeC4).

## 1. Scope Restriction Invariant

- **Diagrams Only**: The rules, color palettes, and styling syntax defined in this skill apply **strictly and exclusively** to diagrams (embedded diagram code blocks and standalone diagram files).
- **No Document Styling**: NEVER apply these color palettes, hex codes, or stroke rules to markdown prose, markdown callouts/alerts, markdown tables, headers, or UI elements outside diagrams.

---

## 2. Mutually Exclusive Policies

Whenever creating, modifying, or styling a diagram, evaluate the following decision tree:

```mermaid
flowchart TD
    Req["Diagram Creation / Modification Request"]
    Dec{"Does the diagram syntax support colour, AND<br/>is there a need to differentiate elements or<br/>emphasize specific critical paths / gates?"}

    P1["<b>POLICY 1</b><br/>Default Uncoloured<br/>Standard DSL theme<br/>Zero custom hex"]
    P2["<b>POLICY 2</b><br/>Universal Palette Sets<br/>Neutral = Differentiation<br/>Emphasized = Focal / Warning"]

    Req --> Dec
    Dec -->|NO| P1
    Dec -->|YES| P2

    classDef neutral fill:#7CA3CA,stroke:#365F8A,stroke-width:2px,color:#0F172A;
    classDef decision fill:#CCA766,stroke:#805D22,stroke-width:2px,color:#0F172A;
    classDef policy1 fill:#94A0B0,stroke:#475569,stroke-width:2px,color:#0F172A;
    classDef policy2 fill:#88C0F0,stroke:#164E94,stroke-width:2.5px,color:#0F172A;

    class Req neutral;
    class Dec decision;
    class P1 policy1;
    class P2 policy2;

    linkStyle 0 stroke:#6E7D8F,stroke-width:1.5px;
    linkStyle 1 stroke:#7B7985,stroke-width:1.5px;
    linkStyle 2 stroke:#1F7AE0,stroke-width:2.5px;
```

### Policy 1: Default Uncolored (Zero Custom Colors)
- **When to Apply**:
 - The diagram represents uniform structure where elements do not need visual categorization.
 - The diagram DSL syntax does not support colors (e.g., plain ASCII diagrams, text trees).
 - The diagram purpose is simple topology where node shapes and connector labels suffice.
- **Rules**:
 - Do NOT apply any custom hex codes, classDef, inline #color, or style overrides.
 - Rely entirely on the rendering engine's native default monochrome / unstyled presentation.

### Policy 2: Universal Contrast-Safe Palette (Differentiation & Emphasis)
- **When to Apply**:
 - Visual categorization is needed to differentiate between distinct groups or categories of elements.
 - Specific elements, containers, or connectors need visual emphasis (focal path, active region, alert state, critical gate).
- **Rules**:
 - Use **ONLY** colours from the authorized palette tables below.
 - **Baseline Uniformity Rule**: Any elements that do not require an additional level of differentiation nor an additional level of emphasis MUST be represented using the same uniform baseline colour set across the diagram. By default, use the primary colour set: `fill:#88C0F0,stroke:#164E94,stroke-width:2.5px,color:#0F172A` (as configured for `policy2` in the Section 2 decision tree diagram). There is no need to add colour differentiation between various node types that are already clearly differentiated via their own unique shapes (for example, standard rectangles vs. database cylinders vs. decision diamonds).
 - **Differentiation**: Apply different **Neutral** colour sets across different element groups only when distinct visual categorization is genuinely required and cannot be conveyed by shape alone.
 - **Emphasis**: Apply **Emphasized** colour sets ONLY to focal elements, active regions, or critical paths. All supporting/routine elements in the same diagram MUST use the uniform baseline colour set or **Neutral** sets to guarantee clear visual hierarchy.
 - **Contrast Guarantees**:
 - All text inside elements and containers is #0F172A (or #6E7D8F on raw canvas), providing 6.5:1 to 9.9:1 contrast.
 - All connector strokes stay in mid-luminance (L ~= 0.19 to 0.21), maintaining 4.1:1 to 4.6:1 contrast against both pure white (#FFFFFF) and dark (#0D1117) backgrounds.

---

## 3. Universal Color Sets

* **Element & Container Sets (Background + Border + Text):**
 - **Neutral** sets use muted mineral fills (L ~= 0.34-0.51) and calm borders (2.5:1-2.8:1 border-to-fill contrast; 1.5px-2px stroke) so baseline structure recedes.
 - **Emphasized** sets lift fill luminance to the upper glare-free satin limit (L ~= 0.48-0.53) while darkening and saturating the border (4.2:1-5.2:1 border-to-fill contrast; 2.5px stroke), boosting #0F172A text contrast to **9.0:1-9.9:1**.
* **Line & Connector Sets (Line Color + Optional Label Set):**
 - Mid-luminance strokes (L ~= 0.19-0.21) maintain **4.1:1-4.6:1** contrast simultaneously against both pure white (#FFFFFF) and dark (#0D1117) themes.
 - **Emphasized** connectors achieve visual separation through high chroma (1.5px-2px neutral vs. 2.5px-3px emphasized stroke) and pair with matching emphasized label badges.

### 1. Canvas & Container Color Sets (Background + Border + Text)

| Classification | Surface / Container Set | Background | Border | Text | Contrast & Usage |
|:---------------|:-------------------------|:------------|:-----------------|:---------|:------------------------------|
| Neutral | Canvas Surface | transparent | none | #6E7D8F | OS bg; 4.2:1L / 4.5:1D text |
| Neutral | Outer Region (Depth 1) | #8E9CAD | #4B596B | #0F172A | Brushed pewter; 6.5:1 text |
| Neutral | Nested Region (Depth 2) | #A1AEBF | #57677A | #0F172A | Silver-slate; 8.1:1 text |
| Neutral | Inner Region (Depth 3) | #B3BFCE | #64748B | #0F172A | Satin mist (L=0.51); 9.6:1 |
| Neutral | External / Boundary Zone | #9E99AD | #5D5670 (dashed) | #0F172A | Shared/trust zone; 6.5:1 text |
| Emphasized | Focus / Active Region | #9EC2E6 | #1B4F8C | #0F172A | 9.6:1 text; 4.5:1 border-fill |
| Emphasized | Restricted / Alert Zone | #E6B3B8 | #822430 | #0F172A | 9.7:1 text; 5.1:1 border-fill |

### 2. Element Color Sets (Background + Border + Text)

| Classification | Element Color Set | Background | Border | Text | Typical Role & Contrast |
|:---------------|:---------------------|:-----------|:---------|:---------|:------------------------------------------|
| Neutral | Muted Cerulean | #7CA3CA | #365F8A | #0F172A | Primary element; 6.8:1 text, 2.5:1 border |
| Neutral | Muted Eucalyptus | #72ABA3 | #2E6B64 | #0F172A | Secondary item; 6.9:1 text, 2.5:1 border |
| Neutral | Mineral Lavender | #A596CA | #5A4982 | #0F172A | Tertiary/async; 6.7:1 text, 2.6:1 border |
| Neutral | Muted Sage | #7EB38A | #386E45 | #0F172A | Positive/valid; 7.4:1 text, 2.6:1 border |
| Neutral | Warm Ochre | #CCA766 | #805D22 | #0F172A | Routine branch; 7.9:1 text, 2.6:1 border |
| Neutral | Dusty Rose | #CF9198 | #823B43 | #0F172A | Handled fault; 7.1:1 text, 2.8:1 border |
| Neutral | Cool Mineral | #94A0B0 | #475569 | #0F172A | Passive/storage; 6.7:1 text, 2.6:1 border |
| Emphasized | Vivid Cobalt | #88C0F0 | #164E94 | #0F172A | Core focal item; 9.2:1 text, 4.3:1 border |
| Emphasized | Vivid Teal | #63CCC2 | #0E5A54 | #0F172A | Key interface; 9.3:1 text, 4.2:1 border |
| Emphasized | Vivid Jade | #72D189 | #165E2B | #0F172A | Target/verified; 9.5:1 text, 4.2:1 border |
| Emphasized | Vivid Amber | #E8BA5E | #7A4106 | #0F172A | Critical gate; 9.9:1 text, 4.5:1 border |
| Emphasized | Vivid Coral | #F5A3A8 | #8F1D2C | #0F172A | Alert/blocking; 9.1:1 text, 4.5:1 border |
| Emphasized | Vivid Iris | #BFAEF5 | #4E2699 | #0F172A | Key rule/event; 9.0:1 text, 5.2:1 border |

### 3. Line & Connector Color Sets (Line Color + Optional Label Set)

L and D denote stroke contrast against light (#FFFFFF) and dark (#0D1117) OS backgrounds; T denotes label text contrast inside the paired label badge. Any emphasized connector can also use the neutral #9AA8B8 / #526071 label badge when quieter inline labels are preferred.

| Classification | Line / Connector Set | Line Color | Label Bg | Label Border | Label Text | Contrast (Light / Dark) |
|:---------------|:---------------------|:-----------|:---------|:-------------|:-----------|:-------------------------|
| Neutral | Standard Connector | #6E7D8F | #9AA8B8 | #526071 | #0F172A | 4.2:1L / 4.5:1D (7.4:1T) |
| Neutral | Muted / Dashed Link | #7B7985 | #A3A1AD | #5A5866 | #0F172A | 4.3:1L / 4.4:1D (7.1:1T) |
| Emphasized | Cobalt Connector | #1F7AE0 | #88C0F0 | #164E94 | #0F172A | 4.3:1L / 4.4:1D (9.2:1T) |
| Emphasized | Teal Connector | #118C82 | #63CCC2 | #0E5A54 | #0F172A | 4.1:1L / 4.6:1D (9.3:1T) |
| Emphasized | Jade Connector | #1F8C46 | #72D189 | #165E2B | #0F172A | 4.3:1L / 4.4:1D (9.5:1T) |
| Emphasized | Amber Connector | #A87114 | #E8BA5E | #7A4106 | #0F172A | 4.2:1L / 4.5:1D (9.9:1T) |
| Emphasized | Coral Connector | #CF515D | #F5A3A8 | #8F1D2C | #0F172A | 4.2:1L / 4.5:1D (9.1:1T) |
| Emphasized | Iris Connector | #8768D9 | #BFAEF5 | #4E2699 | #0F172A | 4.2:1L / 4.5:1D (9.0:1T) |

---

## 4. Diagram DSL Recipes

### A. Mermaid Syntax

#### 1. Containers / Subgraphs
```mermaid
subgraph Region1 ["Outer Region"]
 style Region1 fill:#8E9CAD,stroke:#4B596B,stroke-width:2px,color:#0F172A
 subgraph Region2 ["Active Focus Region"]
 style Region2 fill:#9EC2E6,stroke:#1B4F8C,stroke-width:2.5px,color:#0F172A
 end
end
```

#### 2. Element Classes (classDef)
```mermaid
classDef cerulean fill:#7CA3CA,stroke:#365F8A,stroke-width:2px,color:#0F172A;
classDef eucalyptus fill:#72ABA3,stroke:#2E6B64,stroke-width:2px,color:#0F172A;
classDef mineral fill:#94A0B0,stroke:#475569,stroke-width:2px,color:#0F172A;

classDef vividCobalt fill:#88C0F0,stroke:#164E94,stroke-width:2.5px,color:#0F172A;
classDef vividAmber fill:#E8BA5E,stroke:#7A4106,stroke-width:2.5px,color:#0F172A;
classDef vividCoral fill:#F5A3A8,stroke:#8F1D2C,stroke-width:2.5px,color:#0F172A;

class Node1 cerulean;
class Node2 eucalyptus;
class Node3 vividCobalt;
```

#### 3. Connectors & Links
```mermaid
%% Neutral connector
linkStyle 0 stroke:#6E7D8F,stroke-width:1.5px;
%% Emphasized Cobalt connector
linkStyle 1 stroke:#1F7AE0,stroke-width:2.5px;
%% Emphasized Coral connector
linkStyle 2 stroke:#CF515D,stroke-width:2.5px;
```

---

### B. PlantUML Syntax

```plantuml
@startuml
skinparam DefaultFontColor #0F172A
skinparam ArrowColor #6E7D8F
skinparam ArrowThickness 1.5

' Neutral element definitions
rectangle "Primary Service" as S1 #7CA3CA##365F8A
rectangle "Secondary Service" as S2 #72ABA3##2E6B64
database "Data Store" as DB #94A0B0##475569

' Emphasized elements
rectangle "Active Focus" as F1 #88C0F0##164E94
rectangle "Critical Gate" as G1 #E8BA5E##7A4106
rectangle "Alert Handler" as A1 #F5A3A8##8F1D2C

' Connectors
S1 -[#6E7D8F,thickness=1.5]-> S2: routine
S2 -[#1F7AE0,thickness=2.5]-> F1: critical flow
F1 -[#CF515D,thickness=2.5]-> A1: alert
@enduml
```

---

### C. Graphviz (DOT) Syntax

```dot
digraph G {
 node [shape=box, style="filled,solid", fontname="sans-serif", fontcolor="#0F172A", penwidth=2.0];
 edge [color="#6E7D8F", penwidth=1.5, fontname="sans-serif", fontcolor="#0F172A"];

 // Neutral elements
 S1 [label="Primary Service", fillcolor="#7CA3CA", color="#365F8A"];
 S2 [label="Secondary Service", fillcolor="#72ABA3", color="#2E6B64"];

 // Emphasized elements
 Focus [label="Active Focus", fillcolor="#88C0F0", color="#164E94", penwidth=2.5];
 Alert [label="Alert Handler", fillcolor="#F5A3A8", color="#8F1D2C", penwidth=2.5];

 // Edges
 S1 -> S2;
 S2 -> Focus [color="#1F7AE0", penwidth=2.5];
 Focus -> Alert [color="#CF515D", penwidth=2.5];
}
```

---

## 5. Review & Validation Checklist

Before finalizing any diagram:
- [ ] Does the diagram require differentiation or emphasis? If NO, apply **Policy 1** (zero custom hex).
- [ ] If YES (**Policy 2**), are ALL colors taken from the authorized palette tables?
- [ ] Are emphasized colours reserved strictly for focal/critical items? Are supporting items in neutral sets?
- [ ] Are elements without additional differentiation or emphasis kept in the uniform baseline colour (default: `fill:#88C0F0,stroke:#164E94,stroke-width:2.5px,color:#0F172A`) rather than adding arbitrary colour differentiation when shapes already distinguish them?
- [ ] Is text inside colored elements set to #0F172A?
- [ ] Are connectors using authorized mid-luminance stroke colors (#6E7D8F neutral, or high-chroma emphasized)?
- [ ] Are custom colors strictly confined to diagram code blocks, leaving markdown prose uncolored?
