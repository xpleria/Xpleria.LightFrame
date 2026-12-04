// Cross-platform build: cleans dist/, compiles src/ with tsc (declarations included), and writes the
// publishable dist/package.json with entry points relative to dist/ (replaces the former xcopy step).
import { execFileSync } from 'node:child_process';
import { copyFileSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const dist = join(root, 'dist');
const require = createRequire(join(root, 'package.json'));

rmSync(dist, { recursive: true, force: true });
execFileSync(process.execPath, [require.resolve('typescript/bin/tsc'), '-p', join(root, 'tsconfig.build.json')], {
  cwd: root,
  stdio: 'inherit',
});

const pkg = JSON.parse(readFileSync(join(root, 'package.json'), 'utf8'));
const { scripts, devDependencies, files, exports, main, types, ...publishable } = pkg;
const manifest = {
  ...publishable,
  main: 'index.js',
  types: 'index.d.ts',
  exports: { '.': { types: './index.d.ts', default: './index.js' } },
};
writeFileSync(join(dist, 'package.json'), `${JSON.stringify(manifest, null, 2)}\n`);
copyFileSync(join(root, 'README.md'), join(dist, 'README.md'));

console.log(`Built ${manifest.name}@${manifest.version} into dist/`);
