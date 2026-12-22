# Store Enhanced Copies with attribution and immediate takedown

Memes and film frames are third-party works, and originals are often low quality or disappear. We store an **Enhanced Copy** (AI upscale and de-artefact) with visible attribution and a link to the Meme Source. Every Meme has a "Melden / Entfernen" action that hides it immediately pending Curator review. We knowingly accept some copyright risk for a small, non-commercial demo rather than relying on embeds alone (fragile, low quality). We never generate images that imitate recognisable characters or a specific work's style. That would be a derivative work and legally worse than quoting. When an original is unusable, a neutral **Fallback Illustration** of the situation with the quote is used instead. Meme media is never committed to the repository.

## Considered Options

- Embed-only (YouTube, Reddit oEmbed): legally safest, but breaks when originals are deleted and looks inconsistent.
- AI re-creation "in the style of" the source: rejected because of derivative-work risk.

## Consequences

- The Pipeline's `enhance` step keeps the original and stores the Enhanced Copy as WebP: EXIF orientation applied, metadata dropped (EXIF can carry GPS positions), size brought into range (short side ≥ 720 px, long side ≤ 1600 px) with cubic resampling and light sharpening. It is deterministic and free; an AI upscaler can replace it behind `IImageEnhancer`. Animated images and decompression bombs are kept as they are.
- Imaging uses SkiaSharp (MIT) with its dependency-free Linux native library, which runs in the chiseled images. ImageSharp was rejected: from 3.2 its Release builds require a Six Labors license key, so anyone cloning this repository could not build it, and the last version without the check has known vulnerabilities.
- A Meme cannot be approved without a link to its Meme Source; learners see it with the attribution under every image.
