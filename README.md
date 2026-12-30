# SwarmUI SnapRef

A [SwarmUI](https://github.com/mcmonkeyprojects/SwarmUI) extension for the [SnapRef](https://github.com/ArcAnima/SnapRef) reference adapter for anima. It works with any standard anima model, including turbo.

It also runs [SnapRef Moss](https://huggingface.co/0ppxnhximxr/SnapRef-Moss-v4), the same idea for MOSS Image: pick **Moss v4 (MOSS Image)** as the SnapRef Model. See [MOSS Image](#moss-image).

## Install

Just clone it into your extensions folder. The node is included, and the selected model will be downloaded on the first generation.

Remote comfyui installs will require manually moving the included nodes (`comfy_node/snapref`, and `comfy_node/snapref_moss` for MOSS Image) into that installation's custom node folder. `comfy_node/snapref_moss` is version 4.1.0 with changes of our own: if that installation already has the SnapRef Moss node, replace it rather than putting this one next to it.

## Use

1. Drop your reference picture into the prompt box.
2. Enable the **SnapRef** group.
3. Prompt the model like normal. The snapref repo has some guidelines, but regular prompts should be enough. You don't need to specify character details unless you're trying to change them. Results and flexibility tend to vary with the input image.

Up to five prompt images are used, any more are ignored (four with MOSS Image). With no image in the prompt box, SnapRef does nothing and the image is generated as if the group were off, so you can leave it on.

The **SnapRef Model** list says which model each set of weights is for: the Anima ones end in *(Anima)*, SnapRef Moss in *(MOSS Image)*. SnapRef does nothing when the weights aren't for the chosen model, or the model is neither: the image is generated without it, and SwarmUI's log says so when only the weights are wrong. Settings that are only for the other model are ignored too.

The default SnapRef Model is **v3 (Anima)**, the newest release (764 MB): retrained from scratch, with Style mode and Two Characters in the same file.

There are some extra parameters you can play with which are fairly self explanatory, results vary.

### Two characters

Turn on **SnapRef Two Characters** (needs `v3`) to put two different characters in one image: the first prompt image is one character and the second the other, one image each. Keep the people tag (such as `2girls`) in the prompt and write the scene. With only one image, describe the other character in the prompt.

- It works in *Character & Style* (what it was trained in), *Character* and *Mix*. It's hidden in Style mode, which takes no character from the images.
- In Mix, the first two images are the two characters and up to two after them give the art style; SnapRef Mix Character Images is hidden while it is on.
- More than two images is an error: several images of the same character work only with it off.
- Upstream reads the two pictures one at a time and joins them; the adapter's 2-character branch is what keeps them apart, with no masks or regions.

Without `v3`, you can still stitch two characters side by side into one picture and prompt `2girls`.

Moss v4 has its own version, with up to four people: see [MOSS Image](#moss-image).

### Style mode

Style mode needs `v3` or the `v2s-pre1` preview. It takes only the art style of the prompt images, so describe the character and the scene in the prompt as you would without a reference. Several images should be in the same art style; they can show different characters. The character modes of `v2s-pre1` give the same results as `v2a`.

### Mix mode

Mix takes the character from one image and the art style from another in one generation. It is experimental upstream: the adapter was never trained on the combination. Its style images need `v3` or `v2s-pre1`.

The first prompt image is the character and the next one or two are the style; write only the scene in the prompt. With **SnapRef Mix Character Images** (advanced) at 2, the first two images are two views of the same character and up to two after them are the style, so at most four images are used.

- **SnapRef Strength** is how much the character image counts, **SnapRef Style Strength** how much the style images count.
- The Mix-only parameters (Style Strength, Mix Character Mode, Mix Character Images) are shown only while the mode is Mix.
- **SnapRef Mix Character Mode**: *Character* (default) reads only the character, so the style images set the look. *Character & Style* also brings the character image's own look; the character stays closer to its image and takes less from the style. Try it when the character drifts.
- Fidelity works as in the other modes. SnapRef Megapixels and SnapRef Caption don't apply: Mix reads every image at 1 megapixel with no caption, and refuses other values.

Mix needs the SnapRef (Mix) node: the bundled node has it, and so does the comfy-rust backend. A remote ComfyUI with an older copy of the node gets an error asking to update it.

The bundled Anima node is upstream's current one: the [v3 repository](https://huggingface.co/0ppxnhximxr/snapref-v3)'s node plus upstream's memory and speed changes, and two more image inputs on SnapRef (Advanced). A remote ComfyUI needs that copy for Two Characters: an older node has no `two_characters` input, and ComfyUI drops inputs a node doesn't have without an error.

### MOSS Image

SnapRef Moss is for MOSS Image Base: the prompt pictures are the reference, and only the scene goes in the prompt. Upstream evaluated it at 28 steps, CFG 4, euler / simple. There are three sets of weights in the **SnapRef Model** list:

- **Moss v4 (MOSS Image)** is the newest (2.9 GB). **Moss v4 FP8 (MOSS Image)** is the same weights in 740 MB: stored as FP8 with a scale per row, which the node turns back into BF16 as it loads them. It takes a quarter of the download and gives slightly different details at the same seed.
- **Moss PRE1 (MOSS Image)** is the first one (363 MB): one to four pictures of one character, and nothing else.

With **Moss v4**, the pictures can give the character, the art style, or both. It has Anima's four modes, Two Characters and Mix:

- **SnapRef Mode** works as with Anima. *Character & Style* and *Mix* are two reads at once, one for the character and one for the style. Like every model here it starts in *Character & Style*; upstream's own examples mostly use *Character*.
- **SnapRef Character Strength** and **SnapRef Style Strength** (shown in *Character & Style* and Mix) say how much each of the two reads counts, on top of **SnapRef Strength**: 1 is as trained, 0 leaves that read out (Style at 0 is the same as *Character* mode), 2 is twice. Both start at 1. For a lighter style, upstream suggests keeping Character at 1 and trying Style at 0.6; changing the style can still move the face and the composition. In Mix, they are how much the character pictures and the style pictures count.
- **SnapRef Two Characters** is upstream's *Separate characters*: every picture is a different person, one picture each, from two to four. The group branch only starts at two character pictures, so one picture is an error. It works in the character modes and in Mix, where the first two pictures are the two characters and up to two after them the style; not in Style mode.
- In **Mix**, the first picture (or the first two, with **SnapRef Mix Character Images** at 2) gives the character and the rest the style, as with Anima. **SnapRef Mix Character Mode** at *Character & Style* gives the character pictures to the style read too: they are the node's *C&S* cards.

With **Moss PRE1**, SnapRef Mode, Two Characters and the Mix parameters are hidden (and refused if sent anyway): every picture is read as one character.

Either way:

- Up to four pictures are used, each at up to 0.5 megapixels. All count the same.
- **SnapRef Strength** is how strongly the pictures are read, 1 as trained.
- **SnapRef Fidelity** works as with Anima: lower values give the prompt more room, for example to change the outfit.
- **SnapRef Background** (advanced, shown only with MOSS Image) is which part of each picture the character read uses. *Auto* reads the character only: the picture's transparency when it has some, otherwise the background found by isnetis, the anime segmentation model the adapter's training used for the same step. *Remove* fails instead of reading the whole picture when no background can be found. *Keep* reads the whole picture. It is hidden in Style mode, where every picture is read whole.
- **SnapRef Skip Layer Guidance** (advanced, shown only with MOSS Image, on by default) leaves block 22 out of the negative prompt's pass on every step, as upstream evaluated SnapRef Moss (ComfyUI's SkipLayer Guidance DiT Simple node, single layers `22`). Turn it off for plain CFG.

isnetis (`isnetis.onnx`, about 170 MB) is downloaded into the `background_removal` folder of your models the first time a character is read and the file isn't there. The bundled node finds it there through the `SNAPREF_MOSS_ISNETIS` environment variable, which the extension sets for the ComfyUI it starts. A remote ComfyUI looks in its own `snapref_moss` and `onnx` model folders, then in the Hugging Face cache, downloading it there once unless `SNAPREF_MOSS_NO_DOWNLOAD=1` or `HF_HUB_OFFLINE=1`; either way it needs `onnxruntime` to use it. Without it, the whole picture is read and the node says so once.

SnapRef Moss needs the SnapRef Moss (Advanced) node: the bundled node has it, and so does the comfy-rust backend. **Moss v4** needs version 4 of that node, and the bundled one is 4.1.0. On a backend whose node is older, Moss v4 is refused with an error that says to update: an older node loads the v4 weights without a complaint, as one character branch, and would quietly give poor results.

### Speed and memory

The bundled nodes give the same pictures as upstream's where nothing below says otherwise, but differ in how they get
there. Upstream's own node code hasn't changed since the copies were taken (checked 2026-12-29).

**Strength, Style Strength and Fidelity** no longer leave the attention ComfyUI was told to use. Upstream switches to
PyTorch's attention, run once per picture, as soon as one of them isn't 1.

- With Comfy Kitchen's int8 attention (`--use-ck-attention`) they go in as a bias per key, in the same single call. On an
  RTX 2060 one attention takes 15 ms rather than 40, and an 8-step 768x768 image at Strength 0.7 takes 4.9 s rather than
  6.8 (4.6 at Strength 1). The same seed gives slightly different details than before, because it now has that
  attention's rounding, as Strength 1 always had. SnapRef Moss reads its pictures through it too.
- With Sage Attention (`--use-sage-attention`) the Anima node uses Sage's own log-sum-exp, as suggested in upstream's
  issue 8, and falls back to PyTorch's if that Sage can't give it. This hasn't been run.
- With PyTorch's attention nothing changes: the Anima node's images are identical.

**Low VRAM.** Both nodes hold the references' keys and values (about 0.9 GB per 1 megapixel reference with Anima, 1 GB per
0.5 megapixels with MOSS Image), which ComfyUI's memory management doesn't know about and can't move out.

- With ComfyUI's dynamic VRAM, its default now, they wait on the CPU when they don't fit beside the model and take more than a
  quarter of the VRAM. Each block's share is then copied up when the block runs.
- Where ComfyUI itself streams the model a layer at a time (`--novram`, or a model too large for the card without dynamic
  VRAM), the adapter's matrices wait there too.
- Each node says so in ComfyUI's log. It is slower than having the room, as every block copies its share at every step.
- SnapRef Moss also keeps its matrices, keys and values in bf16 where ComfyUI computes in float32 (a GPU without bf16),
  drops the reading side after encoding, encodes pictures one buffer at a time, and leaves the VRAM to the VAE after each
  run. Much of this follows upstream's open pull request 11.

On a 6 GB RTX 2060 with the int8 MOSS Image and `Moss v4 FP8` at 768x768, two pictures, and one picture in *Character & Style*,
ran out of memory before; both now run, as do two pictures in *Character & Style* with Fidelity below 1. ComfyUI's own
buffer for one whole picture still has to fit while it is encoded: 2 GB for 0.5 megapixels in float32, half that in bf16.

**Anima-3.8B** (52 blocks) is recognised, as Anima-2.9B is: the adapter goes on the original blocks, as in upstream's open
pull request 15. Only the block mapping was checked here, not images.

### Saving the references with the image

Turn on **SnapRef Embed References** (an advanced option, off by default) to save the references in each generated
image's metadata. **Reuse Parameters** on that image then puts them back in the prompt box, so you don't have to find
them again.

- The copies are shrunk to the size SnapRef reads them at anyway (the **SnapRef Megapixels** size; 1 megapixel in Mix,
  0.5 with MOSS Image) and saved as JPEG, or as PNG for MOSS Image pictures with transparency. That adds roughly
  100-400 KB per reference to every image, twice that in WEBP, which stores metadata as UTF-16.
- It works with the PNG and WEBP image formats. JPG metadata holds at most 64 KB, so with JPG generation stops with an error.
- Reuse replaces whatever is in the prompt box with the saved references.
- If you turned off the **Save Files** user setting, Swarm gives you images without any metadata, so the download
  button saves a file with no references (and no prompt or settings either). To keep images off disk and still get
  metadata, leave Save Files on, turn on **Reformat Transient Images** in the user settings, and use the **Do Not Save**
  parameter instead.

## Network connections

The only connections this extension makes are downloads from Hugging Face:

- the weights (`https://huggingface.co/0ppxnhximxr/<repo>/resolve/main/<file>.safetensors`, for example
  `snapref-v3/resolve/main/snapref_v3.safetensors`, `SnapRef-Moss-v4/resolve/main/snapref_moss_v4.safetensors` (2.9 GB) or
  `snapref_moss_v4_fp8.safetensors` (740 MB), or `SnapRef-Moss-PRE1/resolve/main/snapref_moss_v1_pre1.safetensors`),
  once per version, during the first generation with SnapRef enabled that needs that version;
- isnetis (`https://huggingface.co/skytnt/anime-seg/resolve/main/isnetis.onnx`), once, during the first MOSS Image
  generation that reads a character (every mode but Style) while SnapRef Background isn't *Keep*.

To avoid them, put the `.safetensors` file in your LoRA folder, and `isnetis.onnx` in `background_removal` in your
models folder, yourself before generating; nothing is downloaded when they are already there. The bundled ComfyUI nodes
make no connections (the SnapRef Moss node could download isnetis itself, but the extension points it at the file
above).

## Credits

SnapRef, its weights and its ComfyUI node are by [ArcAnima](https://github.com/ArcAnima/SnapRef). SnapRef Moss, its
weights and its ComfyUI node are by [0ppxnhximxr](https://huggingface.co/0ppxnhximxr) ([v4](https://huggingface.co/0ppxnhximxr/SnapRef-Moss-v4),
[PRE1](https://huggingface.co/0ppxnhximxr/SnapRef-Moss-PRE1)). isnetis is
[skytnt's anime-seg](https://huggingface.co/skytnt/anime-seg). This extension only connects them to SwarmUI.

## License

- This extension (`SnapRefExtension.cs`, `SnapRef.csproj`, `Assets/snapref.js`, this README): Apache-2.0, see `LICENSE`.
- `comfy_node/snapref/`: copy of the SnapRef ComfyUI node (upstream commit `9a4dbf2`: the v3 node with upstream's memory
  and speed changes), Apache-2.0, see `comfy_node/snapref/LICENSE`. Modified in `__init__.py` so SnapRef (Advanced) takes
  up to five references (`image_4`, `image_5`, `weight_4`, `weight_5`), and in `__init__.py`, `mix.py` and `mix_attention.py`
  as [Speed and memory](#speed-and-memory) says; otherwise unchanged.
- `comfy_node/snapref_moss/`: copy of the SnapRef Moss ComfyUI node, version 4.1.0 (commit `9a4dbf2` of the SnapRef
  repository, `comfyui_nodes/snapref_moss`), Apache-2.0, see `comfy_node/snapref_moss/LICENSE`. It reads the PRE1 weights
  too. Its README, tests, tools and example workflows are left out. The node ZIP in the SnapRef-Moss-v4 repository is the
  same version. Modified in `core/attn.py`, `core/lora.py`, `core/adapter.py` and `core/runtime.py` as
  [Speed and memory](#speed-and-memory) says; its version is marked `4.1.0+swarm.1`. Otherwise unchanged.
- SnapRef Moss weights: Apache-2.0, see the model cards ([v4](https://huggingface.co/0ppxnhximxr/SnapRef-Moss-v4),
  [PRE1](https://huggingface.co/0ppxnhximxr/SnapRef-Moss-PRE1)).
- SnapRef weights: a derivative of the CircleStone Model under the CircleStone Labs Non-Commercial License v1.2.
  See the [model card](https://huggingface.co/0ppxnhximxr/snapref-v2a).
