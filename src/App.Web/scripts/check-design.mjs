// Design-system guard (specs/design-system.md): component code uses tokens, never raw colours or one-off sizes.
// Fails on hex colours and Tailwind arbitrary values such as text-[13px] or bg-[#fff] in src/app.
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';

const root = new URL('../src/app/', import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1');
const rules = [
  {
    pattern: /#[0-9a-fA-F]{3,8}\b(?![\w-])/g,
    message: 'raw hex colour (use a token class such as text-accent)',
  },
  {
    pattern: /\b[a-z][a-z0-9:-]*-\[[^\]]+\]/g,
    message: 'Tailwind arbitrary value (add a token instead)',
  },
];
// Spartan's generated components (shared/helm) keep their upstream classes; their colours come from
// src/styles/spartan.css, which points every Spartan colour name at a Keystone token.
const skippedFolders = new Set(['helm']);

function* files(dir) {
  for (const name of readdirSync(dir)) {
    const path = join(dir, name);
    if (statSync(path).isDirectory()) {
      if (!skippedFolders.has(name)) yield* files(path);
    } else if (/\.(html|ts|css)$/.test(name) && !name.endsWith('.spec.ts')) yield path;
  }
}

let problems = 0;
for (const file of files(root)) {
  const lines = readFileSync(file, 'utf8').split('\n');
  lines.forEach((line, index) => {
    for (const { pattern, message } of rules) {
      for (const match of line.matchAll(pattern)) {
        problems++;
        console.error(`${file}:${index + 1}: ${message}: ${match[0]}`);
      }
    }
  });
}

if (problems > 0) {
  console.error(`\n${problems} design-system problem(s). See specs/design-system.md.`);
  process.exit(1);
}
console.log('Design-system check passed.');
