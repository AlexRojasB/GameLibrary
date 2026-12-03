# 033 — Game Library logo and tighter sign-in layout (GL-21)

Status: **Implemented** (2026-12-03). Frontend-only. No API, schema or configuration change.

## Problem

The app had no logo: the header showed a "GL" text badge and the PWA/favicon icons were
Angular's defaults. On phones the sign-in card was vertically centered, which left a
large empty band above the form.

## Behavior

1. Original logo `public/logo.svg`: a cream game controller whose right-hand buttons
   form a five-pip die face (video games and board games), on a rounded terracotta
   square using the existing palette (`#c96d3e` → `#873f22`, cream `#fffaf1`).
2. The header brand uses the logo instead of the "GL" badge.
3. Sign in, Create account, Forgot password and Reset password show the logo with
   "Game Library / Play Shelf" above the card. The duplicate "Game Library" eyebrow
   inside those cards is removed. `/health` is unchanged.
4. Auth pages start near the top (`clamp(1.5rem, 6vh, 4rem)` top padding) instead of
   centering in the viewport.
5. PWA icons (72–512 px, full-bleed for `maskable any`, artwork inside the safe zone),
   `favicon.ico` (16/32/48), an SVG favicon and an Apple touch icon come from the logo.
   The document title becomes "Game Library".

## Out of scope

Splash screens, dark theme variants, changes to the manifest name/colors.
