// Run with a checkout of IdlePage (npm ci there first). No npm install at runtime.
import { createRequire } from 'node:module';
import { mkdir, copyFile, readFile } from 'node:fs/promises';
import { resolve, join } from 'node:path';
import { fileURLToPath } from 'node:url';
if (!process.argv[2]) throw new Error('Pass the IdlePage checkout path');
const source = resolve(process.argv[2]);
const target = fileURLToPath(new URL('../plugins/idlepage-reader/online/', import.meta.url));
const { build } = createRequire(join(source, 'package.json'))('esbuild');
const names = {
  application: ['QidianAccessProbe', 'BrowserVisibility','BrowserWindowController'],
  'infrastructure/cache':['ReadingCache'],
  'infrastructure/local-bridge':['LocalBridgeServer','prepareCompanion'],
  'infrastructure/qidian':['openEdgeExtensions','EdgeLifetime','EdgeWindowControl'],
  domain:['readingCache']
};
const exports = Object.entries(names).flatMap(([dir, files]) => files.map(name => `export * from './src/${dir}/${name}';`)).join('\n');
await mkdir(target, { recursive:true });
await build({stdin:{contents:exports,resolveDir:source},absWorkingDir:source,platform:'node',format:'cjs',target:'node20',
  bundle:true,outfile:join(target,'upstream.cjs'),plugins:[{name:'codex-private-profile',setup(b) {
    b.onLoad({filter:/[\\/]edgeProfile\.ts$/},async ({path}) => {
      const original = await readFile(path,'utf8');
      if (!original.includes("'IdlePage/edge-profile'")) throw new Error('Review upstream profile location');
      return {loader:'ts',contents:original.replace("'IdlePage/edge-profile'","'IdlePage-Codex/edge-profile'")};
    });
  }}]});
const {companionFiles} = createRequire(import.meta.url)(join(target,'upstream.cjs'));
await mkdir(join(target,'browser-extension'),{recursive:true});
for (const file of companionFiles)
  await copyFile(join(source,'browser-extension',file),join(target,'browser-extension',file));
await copyFile(join(source,'LICENSE'),join(target,'LICENSE.IdlePage'));
