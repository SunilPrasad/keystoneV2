import { brnClasses, type BrnClassesOptions } from '@spartan-ng/brain/core';
import { type ClassValue } from 'cn';
import { createCn } from 'cn/config';

/**
 * Merges class values and resolves Tailwind CSS conflicts.
 *
 * To customize the merge (e.g. register custom theme values), create your own instance:
 *
 * @example
 * ```ts
 * import { createCn } from 'cn/config';
 *
 * export const hlm = createCn({
 *   extend: { classGroups: { 'font-size': [{ text: ['hero'] }] } },
 * });
 * ```
 */
// Keystone: our own Tailwind theme values (src/styles/tokens.css) must be known to the merge, or a size such as
// text-body is mistaken for a text colour and removes the component's colour (e.g. white text on the button).
export const hlm = createCn({
  extend: {
    classGroups: { 'font-size': [{ text: ['body'] }], rounded: [{ rounded: ['control', 'card'] }] },
  },
});

/**
 * This function dynamically adds and removes classes for a given element without requiring
 * the a class binding (e.g. `[class]="..."`) which may interfere with other class bindings.
 * The classes are merged with `hlm`.
 */
export function classes(
  computed: () => ClassValue[] | string,
  options: Omit<BrnClassesOptions, 'merge'> = {},
) {
  brnClasses(computed, { ...options, merge: hlm });
}
