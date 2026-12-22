# Store Enhanced Copies with attribution and immediate takedown

Memes and film frames are third-party works, and originals are often low quality or disappear. We store an **Enhanced Copy** (AI upscale and de-artefact) with visible attribution and a link to the Meme Source. Every Meme has a "Melden / Entfernen" action that hides it immediately pending Curator review. We knowingly accept some copyright risk for a small, non-commercial demo rather than relying on embeds alone (fragile, low quality). We never generate images that imitate recognisable characters or a specific work's style. That would be a derivative work and legally worse than quoting. When an original is unusable, a neutral **Fallback Illustration** of the situation with the quote is used instead. Meme media is never committed to the repository.

## Considered Options

- Embed-only (YouTube, Reddit oEmbed): legally safest, but breaks when originals are deleted and looks inconsistent.
- AI re-creation "in the style of" the source: rejected because of derivative-work risk.

## Consequences

- The Pipeline's `enhance` step keeps the original and stores the Enhanced Copy as WebP: EXIF orientation applied, metadata dropped (EXIF can carry GPS positions), size brought into range (short side ≥ 720 px, long side ≤ 1600 px) with cubic resampling and light sharpening. It is deterministic and free; an AI upscaler can replace it behind `IImageEnhancer`. Animated images and decompression bombs are kept as they are.
- Imaging uses SkiaSharp (MIT) with its dependency-free Linux native library, which runs in the chiseled images. ImageSharp was rejected: from 3.2 its Release builds require a Six Labors license key, so anyone cloning this repository could not build it, and the last version without the check has known vulnerabilities.
- A Meme cannot be approved without a link to its Meme Source; learners see it with the attribution under every image.
- A Takedown Request can be sent by anyone, signed in or not (5 per hour per IP). It hides the Meme at once: its Tasks leave the game and the public media path returns 404 for its images. Curators see hidden images through the authenticated API. Media responses are cached for 10 minutes instead of forever, so a takedown also reaches browsers and the CDN within that time.
- A Curator restores the Meme or removes it for good; removal sets its Tasks back to draft and deletes its stored images unless another Meme uses the same file. The reporter's contact address is deleted with the decision.
- A Fallback Illustration is made on a Curator's request in three checked steps: a text model writes a brief (generic people and objects, English, at most 300 characters) that is rejected if it names the Meme Source or refers to a style or existing work; an image model draws it with a fixed plain style from `prompts/fallback-illustration.md`, never a style taken from the meme; the German caption is drawn on top (Anton, SIL OFL). Without an image model, or when its budget is spent, the caption goes on a plain background. The Curator chooses per Meme whether learners see it; the Meme Source link stays.
