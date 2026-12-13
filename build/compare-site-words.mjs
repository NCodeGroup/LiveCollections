#!/usr/bin/env node
// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

// Proves that a change only presents a page's text differently: it compares the words of a Markdown page at a Git
// commit with the page in the working tree, and exits 1 at the first word that differs. Case, emphasis stars, list
// markers and white space are ignored, so a paragraph split into a list passes and a word that is added, dropped
// or moved does not.
//
//   node build/compare-site-words.mjs <commit> <path>...
//   node build/compare-site-words.mjs --files <left> <right>

import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';

/** Reduces a page's text to its lower-case words once case, emphasis stars, list markers and white space are gone. */
function wordsOf(text) {
  return text
    .toLowerCase()
    .replaceAll('*', ' ')
    .replace(/^[ \t]*(?:[-+]|\d+[.)])[ \t]+/gm, ' ')
    .split(/\s+/u)
    .filter(Boolean);
}

/** Prints the first difference between two texts, and says whether there was none. */
function compare(name, before, after) {
  const left = wordsOf(before);
  const right = wordsOf(after);
  const length = Math.max(left.length, right.length);

  for (let index = 0; index < length; index++) {
    if (left[index] !== right[index]) {
      const around = (words) => words.slice(Math.max(0, index - 4), index + 4).join(' ');
      console.error(`${name}: the words differ at word ${index + 1}: before "${around(left)}", after "${around(right)}".`);
      return false;
    }
  }

  return true;
}

const [first, ...rest] = process.argv.slice(2);
let same = true;

if (first === '--files' && rest.length === 2) {
  same = compare(`${rest[0]} and ${rest[1]}`, readFileSync(rest[0], 'utf8'), readFileSync(rest[1], 'utf8'));
} else if (first && !first.startsWith('--') && rest.length > 0) {
  for (const path of rest) {
    const before = execFileSync('git', ['show', `${first}:${path}`], { encoding: 'utf8', maxBuffer: 16 * 1024 * 1024 });
    same = compare(path, before, readFileSync(path, 'utf8')) && same;
  }
} else {
  console.error('Usage: node build/compare-site-words.mjs <commit> <path>... | --files <left> <right>');
  process.exit(2);
}

process.exit(same ? 0 : 1);
