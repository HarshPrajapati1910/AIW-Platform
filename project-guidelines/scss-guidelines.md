# SCSS & Styling Architecture Guidelines

This document outlines the styling standards, design token architecture, CSS Custom Properties, component-level SCSS encapsulation, and animation patterns used throughout the **AIW-Platform** frontend.

---

## 1. Core Styling Philosophy

The AIW-Platform user interface is engineered for a **clean, modern, and high-performance developer/knowledge-worker aesthetic**. Rather than relying on heavy utility frameworks like TailwindCSS or generic component libraries, the platform uses a bespoke, pure **Vanilla SCSS** design system.

### Core Principles
1. **Design Token Centric**: All colors, radii, shadows, and fonts are governed by global CSS Custom Properties defined in `:root`. Never use hardcoded hex values in component stylesheets when a design token exists.
2. **Component-Level Encapsulation**: Styles for specific components must reside in their respective `.component.scss` file with Angular's default View Encapsulation (`Emulated`).
3. **Hardware-Accelerated Transitions**: Animations and state transitions prioritize GPU-friendly properties (`transform` and `opacity`) rather than `top`, `left`, `width`, or `height`.
4. **Subtle Micro-Interactions**: Hover elevations, pulse glows, and smooth slide-ins communicate system state (loading, dirty, active, success) without distracting the user.

---

## 2. Global Design System Tokens (`src/styles.scss`)

The primary design tokens are declared at the root level in [`src/styles.scss`](file:///f:/AI%20Agent%20Projects/AIW-Platform/frontend/src/styles.scss):

```scss
:root {
  /* Typography */
  --font-heading: 'Plus Jakarta Sans', -apple-system, BlinkMacSystemFont, sans-serif;
  --font-body: 'Inter', -apple-system, BlinkMacSystemFont, sans-serif;

  /* Brand & Accent Palettes */
  --color-primary: #4f46e5;          /* Indigo 600 - Primary brand action */
  --color-primary-hover: #4338ca;    /* Indigo 700 - Hover state */
  --color-primary-light: rgba(79, 70, 229, 0.08); /* 8% Tint for badge backgrounds */
  --color-accent: #06b6d4;           /* Cyan 500 - AI accents & secondary gradients */
  
  /* Background & Surface Colors */
  --color-bg-main: #f8fafc;          /* Slate 50 - Page backdrop */
  --color-card-bg: #ffffff;          /* Pure white card and drawer surface */
  --color-text-main: #0f172a;        /* Slate 900 - Headings and primary text */
  --color-text-muted: #64748b;       /* Slate 500 - Secondary captions & previews */
  --color-text-light: #94a3b8;       /* Slate 400 - Placeholders & subtle icons */
  
  /* Borders & Focus Rings */
  --color-border: #e2e8f0;          /* Slate 200 - Card and input borders */
  --color-border-hover: #cbd5e1;    /* Slate 300 - Interactive border hover */
  --color-border-focus: #818cf8;    /* Indigo 400 - Focused element outline */

  /* Functional Status Colors */
  --color-success: #10b981;          /* Emerald 500 - Validated states & pulse dots */
  --color-danger: #ef4444;           /* Red 500 - Deletion & critical risks */
  --color-warning: #f59e0b;          /* Amber 500 - Medium severity & caution */

  /* Depth & Elevation */
  --shadow-sm: 0 1px 2px 0 rgba(0, 0, 0, 0.05);
  --shadow-md: 0 4px 6px -1px rgba(0, 0, 0, 0.1), 0 2px 4px -1px rgba(0, 0, 0, 0.06);
  --shadow-lg: 0 10px 15px -3px rgba(0, 0, 0, 0.1), 0 4px 6px -2px rgba(0, 0, 0, 0.05);
  --shadow-xl: 0 20px 25px -5px rgba(0, 0, 0, 0.1), 0 10px 10px -5px rgba(0, 0, 0, 0.04);
  --shadow-glow: 0 0 20px rgba(79, 70, 229, 0.35); /* Electric indigo AI glow */

  /* Corner Radii */
  --radius-sm: 8px;
  --radius-md: 12px;
  --radius-lg: 16px;
  --radius-xl: 24px;
}
```

---

## 3. Typography Standards

The platform adopts a dual-font hierarchy:
- **Headings (`h1` through `h6`)**: Use `var(--font-heading)` (`Plus Jakarta Sans`) with a tighter letter-spacing of `-0.02em` for modern editorial clarity.
- **Body & Inputs**: Use `var(--font-body)` (`Inter`) with a line height of `1.5` and `-webkit-font-smoothing: antialiased` for optimal legibility at all font sizes.

### Recommended Hierarchy Table
| Element / Role | Font Family | Size | Weight | Tracking / Letter Spacing | Color |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Page Hero (`h1`)** | Plus Jakarta Sans | `1.75rem` (28px) | `700` | `-0.025em` | `var(--color-text-main)` |
| **Section Title (`h2`)** | Plus Jakarta Sans | `1.25rem` (20px) | `700` | `-0.02em` | `var(--color-text-main)` |
| **Drawer Header (`h3`)** | Plus Jakarta Sans | `1.05rem` (17px) | `700` | `-0.015em` | `var(--color-text-main)` |
| **Card Title** | Plus Jakarta Sans | `1.00rem` (16px) | `600` | `-0.01em` | `var(--color-text-main)` |
| **Body Content / Editor** | Inter | `0.95rem` (15px) | `400` | Normal | `var(--color-text-main)` |
| **Captions / Previews** | Inter | `0.85rem` (13.6px)| `400` | Normal | `var(--color-text-muted)` |
| **Badges / Model Tags** | Inter | `0.72rem` (11.5px)| `600` | `+0.02em` | `#475569` |

---

## 4. Keyframe Animations & Micro-Interactions

Global animations are defined in [`src/styles.scss`](file:///f:/AI%20Agent%20Projects/AIW-Platform/frontend/src/styles.scss) and can be leveraged across all component stylesheets:

### 4.1 Pulse Glow (`pulseGlow`)
Used on active AI cards or scanning indicators:
```scss
@keyframes pulseGlow {
  0%, 100% {
    box-shadow: 0 0 15px rgba(79, 70, 229, 0.2);
    border-color: rgba(79, 70, 229, 0.6);
  }
  50% {
    box-shadow: 0 0 30px rgba(79, 70, 229, 0.45);
    border-color: rgba(79, 70, 229, 1);
  }
}
```

### 4.2 Smooth Slide In (`slideInRight`)
Used for the slide-out AI Intelligence Drawer in [`analysis-drawer.component.scss`](file:///f:/AI%20Agent%20Projects/AIW-Platform/frontend/src/app/features/documents/components/analysis-drawer/analysis-drawer.component.scss):
```scss
@keyframes slideInRight {
  from {
    transform: translateX(100%);
    opacity: 0;
  }
  to {
    transform: translateX(0);
    opacity: 1;
  }
}
```
*Note the cubic-bezier easing: `cubic-bezier(0.16, 1, 0.3, 1)` yields a frictionless, premium spring effect.*

### 4.3 Subtle Bounce (`bounceSubtle`)
Used for drag-and-drop icon affordances and attention prompts:
```scss
@keyframes bounceSubtle {
  0%, 100% { transform: translateY(0); }
  50% { transform: translateY(-6px); }
}
```

### 4.4 Infinite Loading Spin (`spin`)
```scss
@keyframes spin {
  from { transform: rotate(0deg); }
  to { transform: rotate(360deg); }
}
```

---

## 5. Component Styling Patterns

### 5.1 AI Gradient Sparkle Icon Pattern
Used across the brand logo, AI analyze buttons, and drawer headers:
```scss
.ai-sparkle-icon {
  width: 36px;
  height: 36px;
  border-radius: var(--radius-sm);
  background: linear-gradient(135deg, #4f46e5 0%, #06b6d4 100%);
  color: #ffffff;
  display: flex;
  align-items: center;
  justify-content: center;
  box-shadow: 0 4px 12px rgba(79, 70, 229, 0.25);
}
```

### 5.2 Pulse Indicator Dot
Displays live online status or active model inference:
```scss
.pulse-dot {
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background-color: var(--color-success);
  box-shadow: 0 0 8px var(--color-success);
}
```

### 5.3 Button Hierarchy
```scss
/* Primary Action Button */
.btn-primary {
  background: var(--color-primary);
  color: #ffffff;
  border: none;
  border-radius: var(--radius-sm);
  padding: 0.6rem 1.1rem;
  font-weight: 600;
  font-size: 0.88rem;
  display: inline-flex;
  align-items: center;
  gap: 0.5rem;
  cursor: pointer;
  transition: all 0.15s ease;

  &:hover:not(:disabled) {
    background: var(--color-primary-hover);
    box-shadow: 0 4px 12px rgba(79, 70, 229, 0.25);
  }

  &:disabled {
    opacity: 0.6;
    cursor: not-allowed;
  }
}

/* AI Sparkle Button */
.btn-ai-sparkle {
  background: linear-gradient(135deg, #4f46e5 0%, #06b6d4 100%);
  color: #ffffff;
  border: none;
  box-shadow: 0 4px 14px rgba(79, 70, 229, 0.3);

  &:hover:not(:disabled) {
    box-shadow: 0 6px 20px rgba(79, 70, 229, 0.45);
    transform: translateY(-1px);
  }
}

/* Icon-only Button */
.icon-btn {
  width: 34px;
  height: 34px;
  border-radius: var(--radius-sm);
  border: 1px solid var(--color-border);
  background: #ffffff;
  color: var(--color-text-muted);
  display: flex;
  align-items: center;
  justify-content: center;
  cursor: pointer;
  transition: all 0.15s ease;

  &:hover {
    background: var(--color-bg-main);
    color: var(--color-text-main);
    border-color: var(--color-border-hover);
  }
}
```

### 5.4 Drag-and-Drop Drop Zone (`.drop-zone`)
Defined in [`document-list.component.scss`](file:///f:/AI%20Agent%20Projects/AIW-Platform/frontend/src/app/features/documents/pages/document-list/document-list.component.scss):
```scss
.drop-zone {
  border: 2px dashed var(--color-border);
  border-radius: var(--radius-md);
  padding: 2.25rem 1.5rem;
  background: #ffffff;
  transition: all 0.2s cubic-bezier(0.16, 1, 0.3, 1);
  cursor: pointer;

  &:hover {
    border-color: var(--color-border-focus);
    background: rgba(79, 70, 229, 0.02);
  }

  &.drag-over {
    border-color: var(--color-primary);
    background: var(--color-primary-light);
    box-shadow: var(--shadow-glow);
    transform: scale(1.005);
  }
}
```

### 5.5 Pill Navigation Tabs (`.insight-nav-tabs`)
Used in the AI Analysis drawer to switch between insight dimensions:
```scss
.insight-nav-tabs {
  display: flex;
  align-items: center;
  gap: 0.35rem;
  padding: 0.5rem 1.25rem;
  background: #f8fafc;
  border-bottom: 1px solid var(--color-border);

  .nav-tab {
    padding: 0.35rem 0.75rem;
    font-size: 0.78rem;
    font-weight: 600;
    color: var(--color-text-muted);
    border-radius: 20px;
    background: transparent;
    border: none;
    cursor: pointer;
    transition: all 0.15s ease;

    &:hover {
      color: var(--color-text-main);
      background: #e2e8f0;
    }

    &.active {
      color: #ffffff;
      background: var(--color-primary);
      box-shadow: 0 2px 6px rgba(79, 70, 229, 0.3);
    }
  }
}
```

---

## 6. Layout & Responsive Breakpoints

| Breakpoint | Window Width | Layout Behaviors |
| :--- | :--- | :--- |
| **Mobile** | `< 768px` | - Full-width single column layout<br/>- Drawer expands to `100vw`<br/>- Headers stack vertically with actions aligned |
| **Tablet** | `768px - 1024px` | - Document cards switch to 2-column grid<br/>- Drawer width fixed to `400px` |
| **Desktop** | `> 1024px` | - 3-column document card grid<br/>- Drawer width fixed to `480px` side-by-side with document editor |

### Media Query Mixin Practice
When targeting responsive layouts, structure queries inside the selector:
```scss
.document-grid {
  display: grid;
  grid-template-columns: repeat(3, 1fr);
  gap: 1.5rem;

  @media (max-width: 1024px) {
    grid-template-columns: repeat(2, 1fr);
  }

  @media (max-width: 640px) {
    grid-template-columns: 1fr;
  }
}
```

---

## 7. Do's and Don'ts

### ✅ DO:
- Use CSS variables for all theme colors (`var(--color-primary)`, `var(--color-border)`).
- Keep component-specific SCSS files scoped to their respective Angular components.
- Animate `opacity` and `transform` for 60fps rendering performance.
- Use `rem` units for padding, margins, and typography to respect user accessibility preferences.
- Include `:focus-visible` styles on all interactive buttons and inputs for keyboard navigation.

### ❌ DO NOT:
- Do NOT use `!important` unless strictly overriding third-party style injection.
- Do NOT hardcode arbitrary colors like `#3b82f6` or `#e5e7eb` directly in component stylesheets.
- Do NOT nest SCSS selectors more than 3 levels deep (`.parent { .child { .subchild { ... } } }`) to prevent excessive CSS specificity.
- Do NOT install TailwindCSS or external utility bundles without explicit platform design review.
