// Usage: node make-gif.mjs <directory with frames> <directory for demo.gif and demo.png>
import { readFile, stat } from 'node:fs/promises';
import sharp from 'sharp';

const [from, to] = process.argv.slice(2);
const MAX_BYTES = 5 * 1024 * 1024;
const WIDTH = 1200;

const frames = JSON.parse(await readFile(`${from}/frames.json`, 'utf8'));
const images = await Promise.all(frames.map((f) => sharp(`${from}/${f.file}`).resize({ width: WIDTH }).png().toBuffer()));
await sharp(images, { join: { animated: true } })
  .gif({ delay: frames.map((f) => f.ms), loop: 0, colours: 256, dither: 0, effort: 10 })
  .toFile(`${to}/demo.gif`);
await sharp(`${from}/still.png`).png({ palette: true, colours: 256, effort: 10 }).toFile(`${to}/demo.png`);

const { size } = await stat(`${to}/demo.gif`);
const seconds = frames.reduce((sum, f) => sum + f.ms, 0) / 1000;
console.log(`demo.gif: ${frames.length} frames, ${seconds.toFixed(0)} s, ${(size / 1024 / 1024).toFixed(2)} MB`);
if (size >= MAX_BYTES) throw new Error('demo.gif must stay below 5 MB');
