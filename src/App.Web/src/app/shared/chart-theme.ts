/**
 * Colours for charts, read from the design tokens (src/styles/tokens.css) so charts match the rest of the app.
 * Chart.js draws on a canvas and can't use token classes.
 */
export interface ChartColours {
  accent: string;
  accentTint: string;
  text: string;
  textMuted: string;
  border: string;
  success: string;
  danger: string;
  dangerBg: string;
}

export function chartColours(): ChartColours {
  const styles = getComputedStyle(document.documentElement);
  const token = (name: string) => styles.getPropertyValue(`--color-${name}`).trim();
  return {
    accent: token('accent'),
    accentTint: token('accent-tint'),
    text: token('text'),
    textMuted: token('text-muted'),
    border: token('border'),
    success: token('success'),
    danger: token('danger'),
    dangerBg: token('danger-bg'),
  };
}
