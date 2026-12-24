using FreneticUtilities.FreneticExtensions;
using ImageMagick;
using Newtonsoft.Json.Linq;
using SwarmUI.Builtin_ComfyUIBackend;
using SwarmUI.Core;
using SwarmUI.Media;
using SwarmUI.Text2Image;
using SwarmUI.Utils;
using System.IO;

namespace BetaDoggo.Extensions.SnapRef;

/// <summary>Adds the SnapRef reference adapters, for Anima (https://github.com/ArcAnima/SnapRef, https://huggingface.co/0ppxnhximxr/snapref-v3) and for MOSS Image (SnapRef Moss, https://huggingface.co/0ppxnhximxr/SnapRef-Moss-v4 and https://huggingface.co/0ppxnhximxr/SnapRef-Moss-PRE1), with the prompt box images as the reference.</summary>
public class SnapRefExtension : Extension
{
    public const string FeatureID = "snapref";

    /// <summary>Set when the backend has the SnapRef (Mix) node (<c>SnapRefMixSockets</c>), which Mix mode sends.</summary>
    public const string MixFeatureID = "snapref_mix";

    /// <summary>Set when the backend has the SnapRef Moss (Advanced) node (<c>SnapRefMossAdvanced</c>), which the MOSS Image weights send.</summary>
    public const string MossFeatureID = "snapref_moss";

    /// <summary>Set when the backend's SnapRef Moss node is version 4 or newer, which the v4 weights need. The node kept its name, so this is read off its <c>mode</c> input.</summary>
    public const string MossV4FeatureID = "snapref_moss_v4";

    /// <summary>Set when the backend has <c>SkipLayerGuidanceDiTSimple</c>, which SnapRef Moss is evaluated with.</summary>
    public const string SkipLayerFeatureID = "snapref_skip_layer";

    /// <summary>The block SnapRef Moss's workflows leave out of the negative pass (<c>SkipLayerGuidanceDiTSimple</c>, <c>single_layers</c>).</summary>
    public const string MossSkipLayers = "22";

    /// <summary>Most prompt images SnapRef Moss reads: its node has inputs image_1 to image_4.</summary>
    public const int MaxMossReferences = 4;

    /// <summary>isnetis (skytnt/anime-seg), the background matte SnapRef Moss was trained with, kept in the models' <c>background_removal</c> folder.</summary>
    public const string IsnetisFile = "isnetis.onnx", IsnetisUrl = "https://huggingface.co/skytnt/anime-seg/resolve/main/isnetis.onnx", IsnetisHash = "f15622d853e8260172812b657053460e20806f04b9e05147d49af7bed31a6e99";

    /// <summary>Most prompt images used as references: the bundled SnapRef (Advanced) node has inputs image to image_5.</summary>
    public const int MaxReferences = 5;

    /// <summary>A downloadable set of SnapRef weights, shown as <paramref name="Label"/>. <paramref name="HasStyleMode"/> is true when the adapter carries the style branch that Style mode needs, <paramref name="HasTwoCharacters"/> when it carries the branch for different characters that Two Characters needs. <paramref name="Moss"/> marks SnapRef Moss, for MOSS Image; the others are for Anima. <paramref name="MossV4"/> marks the v4 SnapRef Moss weights, which only the v4 node reads right.</summary>
    public record class SnapRefWeights(string Repo, string FileName, string Hash, string Label, bool HasStyleMode = false, bool Moss = false, bool HasTwoCharacters = false, bool MossV4 = false)
    {
        public string Url => $"https://huggingface.co/0ppxnhximxr/{Repo}/resolve/main/{FileName}";
    }

    /// <summary>All known SnapRef weights, keyed by the value of <see cref="ModelVersion"/>. Hashes are from the SHA256SUMS file of each repo.</summary>
    public static Dictionary<string, SnapRefWeights> Weights = new()
    {
        ["v3"] = new("snapref-v3", "snapref_v3.safetensors", "bb386052eb97e8339c26711c05d297fbd5e7e555dedf29ab2f01542b62bbc655", "v3 (Anima)", HasStyleMode: true, HasTwoCharacters: true),
        ["v2a"] = new("snapref-v2a", "snapref_v2a.safetensors", "8a22fc28d060447544eda283b36efe2dcdbad7422cbc0b8d42828d55a8a61ab4", "v2a (Anima)"),
        ["v1a"] = new("snapref-v1a", "snapref_v1a.safetensors", "0b8c6897845bb721c46977eae034a95492aa39cf22342b345f7e0315f4bd81fd", "v1a (Anima)"),
        ["v1b"] = new("snapref-v1b", "snapref_v1b.safetensors", "a64f273a51c2f1db3e484507d8d4e74e1c98f74e2f4810cd1a86293a89599fc3", "v1b (Anima)"),
        ["v2s-pre1"] = new("snapref-v2s", "snapref_v2s_pre1.safetensors", "95f91797827cbf5efd86e29fac5b2646df1505d46acb20f913877b3c9a429609", "v2s-pre1 (Anima)", HasStyleMode: true),
        ["moss-v4"] = new("SnapRef-Moss-v4", "snapref_moss_v4.safetensors", "0246b96a35a138c0a989f8f4b0cc79a142fad9ba62fe57accea93444f209f33c", "Moss v4 (MOSS Image)", HasStyleMode: true, HasTwoCharacters: true, Moss: true, MossV4: true),
        ["moss-v4-fp8"] = new("SnapRef-Moss-v4", "snapref_moss_v4_fp8.safetensors", "b8ab715273184e04524ac20be11fde44883d8a54acb3a330a5953fae3584eae9", "Moss v4 FP8 (MOSS Image)", HasStyleMode: true, HasTwoCharacters: true, Moss: true, MossV4: true),
        ["moss-pre1"] = new("SnapRef-Moss-PRE1", "snapref_moss_v1_pre1.safetensors", "6cb398e06bdf58772c2632e1677078ae18ec94d4caaca69c6bc7895b65e7a1ad", "Moss PRE1 (MOSS Image)", Moss: true)
    };

    public static T2IRegisteredParam<string> ModelVersion, Mode, MixCharacterMode, RefCaption, Background;

    public static T2IRegisteredParam<double> Strength, StyleStrength, CharacterStrength, Fidelity, RefMegapixels;

    public static T2IRegisteredParam<int> MixCharacterImages;

    public static T2IRegisteredParam<bool> SkipLayer, TwoCharacters;

    public static T2IRegisteredParam<bool> EmbedReferences;

    public static T2IParamGroup SnapRefGroup;

    /// <summary>Key in the image metadata's extra data that holds the embedded references, as a list of JPEG data URLs. Read back by Assets/snapref.js.</summary>
    public const string EmbeddedReferencesKey = "snapref_references";

    public override void OnPreInit()
    {
        // Self-started ComfyUI instances load the bundled node pack from here
        ComfyUISelfStartBackend.CustomNodePaths.Add(Path.GetFullPath(Path.Join(FilePath, "comfy_node")));
        // Hides the parameters that don't apply to the chosen model and mode
        ScriptFiles.Add("Assets/snapref.js");
    }

    public override void OnInit()
    {
        ComfyUIBackendExtension.NodeToFeatureMap["SnapRef"] = FeatureID;
        ComfyUIBackendExtension.NodeToFeatureMap["SnapRefMixSockets"] = MixFeatureID;
        ComfyUIBackendExtension.NodeToFeatureMap["SnapRefMossAdvanced"] = MossFeatureID;
        ComfyUIBackendExtension.NodeToFeatureMap["SkipLayerGuidanceDiTSimple"] = SkipLayerFeatureID;
        // v4 kept the node's name: an older node loads the v4 weights as one character branch, without an error, so the v4 weights wait for a node that has the mode input
        ComfyUIBackendExtension.RawObjectInfoParsers.Add(raw =>
        {
            if (raw["SnapRefMossAdvanced"]?["input"]?["optional"]?["mode"] is not null)
            {
                ComfyUIBackendExtension.FeaturesSupported.Add(MossV4FeatureID);
            }
        });
        // The SnapRef Moss node looks for isnetis in this variable first: a self-started ComfyUI then uses the same file as every other backend instead of downloading its own
        string isnetis = Utilities.CombinePathWithAbsolute(Program.ServerSettings.Paths.ActualModelRoot, "background_removal", IsnetisFile);
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SNAPREF_MOSS_ISNETIS")))
        {
            Environment.SetEnvironmentVariable("SNAPREF_MOSS_ISNETIS", isnetis);
        }
        SnapRefGroup = new("SnapRef", Toggles: true, Open: false, Description: "Reference adapter for Anima and MOSS Image: uses the images in the prompt box as the reference.\nIn the character modes, write only the scene in the prompt, and every image must show the same character.\nIn Style mode, write the character and the scene, and the images should share one art style.\nIn Mix mode, the first image gives the character and the next ones the art style; write only the scene.\nWith Two Characters on (v3, or Moss v4), the first two images are two different characters (with Moss v4, up to four).\nUp to 5 images are used (4 in Mix and with MOSS Image; 2 characters with Two Characters on Anima).");
        ModelVersion = T2IParamTypes.Register<string>(new("SnapRef Model", "[SnapRef]\nWhich SnapRef weights to use, and the model they are for. Missing weights are downloaded automatically on first use.\n'v3' is the newest Anima release: retrained, with Style mode and Two Characters in one file (764 MB).\n'v2a' has a much stronger 'Character' mode than 'v1'.\n'v1b' has twice the LoRA rank of 'v1a'.\n'v2s-pre1' is a preview that adds Style mode; its character modes give the same results as 'v2a'.\n'Moss v4' is the newest for MOSS Image: Character, Character & Style, Style and Mix modes, and Two Characters with up to four people (2.9 GB).\n'Moss v4 FP8' is the same weights in a quarter of the download (740 MB), with slightly different details at the same seed.\n'Moss PRE1' is the first one for MOSS Image: up to 4 pictures of one character, with its background removed.",
            "v3", GetValues: _ => [.. Weights.Select(w => $"{w.Key}///{w.Value.Label}")], Group: SnapRefGroup, FeatureFlag: FeatureID, OrderPriority: 1, ChangeWeight: 2
            ));
        Mode = T2IParamTypes.Register<string>(new("SnapRef Mode", "[SnapRef]\n'Character & Style' takes the character and the art style from the picture.\n'Character' takes only the character, the style comes from the model and your prompt.\n'Style' takes only the art style; write the character in the prompt.\n'Mix' takes the character from the first image and the art style from the next ones; write only the scene.\nStyle mode and Mix's style images need 'v3', 'v2s-pre1' or 'Moss v4'; Mix is experimental with Anima.\nHidden with 'Moss PRE1', which always reads the character.",
            "cs", GetValues: _ => ["cs///Character & Style", "char///Character", "style///Style", "mix///Mix"], Group: SnapRefGroup, FeatureFlag: FeatureID, OrderPriority: 2
            ));
        TwoCharacters = T2IParamTypes.Register<bool>(new("SnapRef Two Characters", "[SnapRef]\nThe first two images are two DIFFERENT characters, one image each (off: every image shows the same character). Needs 'v3', or 'Moss v4' with MOSS Image.\nWith one image, describe the other character in the prompt. Keep the people tag (such as 2girls) and write the scene.\nWith Moss v4, every image is another character, up to four, and there have to be at least two.\nWorks in 'Character & Style' (as trained), 'Character' and 'Mix' (where the two images after them give the art style); not in Style mode.",
            "false", IgnoreIf: "false", Group: SnapRefGroup, FeatureFlag: FeatureID, OrderPriority: 2.5
            ));
        Strength = T2IParamTypes.Register<double>(new("SnapRef Strength", "[SnapRef]\nHow much the picture counts.\n1 is as trained, 0 is off, 2 is twice.\nIn Mix mode, how much the character images count.\nWith Moss v4 in 'Character & Style' and Mix mode, SnapRef Character Strength and SnapRef Style Strength scale the character read and the style read.",
            "1", Min: 0, Max: 2, Step: 0.05, ViewType: ParamViewType.SLIDER, Group: SnapRefGroup, FeatureFlag: FeatureID, OrderPriority: 3, Examples: ["0.5", "1", "1.5"]
            ));
        CharacterStrength = T2IParamTypes.Register<double>(new("SnapRef Character Strength", "[SnapRef]\nMOSS Image with 'Moss v4' only, in 'Character & Style' and Mix mode: how much the character read counts, on top of SnapRef Strength.\n1 is as trained, 0 takes no character from the pictures (as Style mode does), 2 is twice.\nThe style read has its own SnapRef Style Strength. Keep this at 1 and lower that one for a lighter touch.",
            "1", Min: 0, Max: 2, Step: 0.05, ViewType: ParamViewType.SLIDER, Group: SnapRefGroup, FeatureFlag: FeatureID, OrderPriority: 3.05, Examples: ["0.5", "1", "1.5"]
            ));
        StyleStrength = T2IParamTypes.Register<double>(new("SnapRef Style Strength", "[SnapRef]\nHow much the style counts.\nIn Mix mode, the style images; with 'Moss v4' also in 'Character & Style' mode, where it is the style read, on top of SnapRef Strength.\n1 is as trained, 0 leaves the style out, 2 is twice.",
            "1", Min: 0, Max: 2, Step: 0.05, ViewType: ParamViewType.SLIDER, Group: SnapRefGroup, FeatureFlag: FeatureID, OrderPriority: 3.1, Examples: ["0.5", "1", "1.5"]
            ));
        MixCharacterMode = T2IParamTypes.Register<string>(new("SnapRef Mix Character Mode", "[SnapRef]\nMix mode only: how the character image is read.\n'Character' takes only the character, so the style images set the look (the most style).\n'Character & Style' also brings the character image's own look: the character stays closer to its image and takes less from the style images. Try it when the character drifts.",
            "char", GetValues: _ => ["char///Character", "cs///Character & Style"], Group: SnapRefGroup, FeatureFlag: FeatureID, OrderPriority: 3.2
            ));
        MixCharacterImages = T2IParamTypes.Register<int>(new("SnapRef Mix Character Images", "[SnapRef]\nMix mode only: how many of the first prompt images show the character (two views of the same character, such as a portrait and a full body shot).\nUp to two of the images after them give the art style.\nWith SnapRef Two Characters on, the first two images are the two characters instead.",
            "1", Min: 1, Max: 2, Group: SnapRefGroup, FeatureFlag: FeatureID, OrderPriority: 3.3, IsAdvanced: true
            ));
        Fidelity = T2IParamTypes.Register<double>(new("SnapRef Fidelity", "[SnapRef]\n1 keeps every detail of the picture, lower values follow the prompt more freely.\nValues below 1 are about 12% slower.",
            "1", Min: 0, Max: 1, Step: 0.05, ViewType: ParamViewType.SLIDER, Group: SnapRefGroup, FeatureFlag: FeatureID, OrderPriority: 4, Examples: ["0.5", "0.8", "1"]
            ));
        RefMegapixels = T2IParamTypes.Register<double>(new("SnapRef Megapixels", "[SnapRef]\nThe picture is shrunk (never enlarged) to this area, keeping its aspect ratio.\nSnapRef is trained at 1 or below.\nMix mode always uses 1.",
            "1", Min: 0.25, Max: 2, Step: 0.05, ViewType: ParamViewType.SLIDER, Group: SnapRefGroup, FeatureFlag: FeatureID, OrderPriority: 5, IsAdvanced: true
            ));
        Background = T2IParamTypes.Register<string>(new("SnapRef Background", "[SnapRef]\nMOSS Image only: which part of each picture the character read uses.\n'Auto' reads the character only: the picture's transparency when it has some, else the background found by isnetis (downloaded on first use, about 170 MB).\n'Remove' is the same, but fails instead of reading the whole picture when no background can be found.\n'Keep' reads the whole picture, background included.\nPictures read as style always use the whole picture.",
            "auto", GetValues: _ => ["auto///Auto", "remove///Remove", "keep///Keep"], Group: SnapRefGroup, FeatureFlag: FeatureID, OrderPriority: 4.5, IsAdvanced: true
            ));
        SkipLayer = T2IParamTypes.Register<bool>(new("SnapRef Skip Layer Guidance", "[SnapRef]\nMOSS Image only: leaves block 22 out of the negative prompt's pass on every step, as SnapRef Moss was evaluated (ComfyUI's SkipLayerGuidanceDiTSimple, single_layers 22).\nOn by default; turn it off for plain CFG.",
            "true", Group: SnapRefGroup, FeatureFlag: FeatureID, OrderPriority: 4.6, IsAdvanced: true
            ));
        RefCaption = T2IParamTypes.Register<string>(new("SnapRef Caption", "[SnapRef]\nOptional appearance tags of the picture (gender, solo, hair, eyes, outfit), with no name or artist.\nEmpty works. Not available in Mix mode.",
            "", IgnoreIf: "", Group: SnapRefGroup, FeatureFlag: FeatureID, OrderPriority: 6, IsAdvanced: true
            ));
        EmbedReferences = T2IParamTypes.Register<bool>(new("SnapRef Embed References", "[SnapRef]\nSaves copies of the reference images in the metadata of every generated image, so 'Reuse Parameters' puts them back in the prompt box.\nThe copies are shrunk to the size SnapRef reads them at anyway (SnapRef Megapixels; 1 megapixel in Mix, 0.5 with MOSS Image), and saved as JPEG (PNG for MOSS Image pictures with transparency).\nEach image gets bigger, by roughly 100-400 KB per reference (twice that in WEBP, which stores metadata as UTF-16).\nWorks with the PNG and WEBP image formats. Not with JPG: its metadata holds at most 64 KB, so the references wouldn't fit.\nIf the 'Save Files' user setting is off, downloaded images have no metadata at all, so nothing is embedded in them. Use the 'Do Not Save' parameter with 'Reformat Transient Images' on instead.",
            "false", IgnoreIf: "false", Group: SnapRefGroup, FeatureFlag: FeatureID, OrderPriority: 7, IsAdvanced: true
            ));
        // -9.5 is after the model loader (LoRAs included), and before the steps that would otherwise act on the prompt images (-7)
        WorkflowGenerator.AddStep(g =>
        {
            if (!g.UserInput.TryGet(ModelVersion, out string version))
            {
                return;
            }
            if (!g.Features.Contains(FeatureID))
            {
                throw new SwarmUserErrorException("SnapRef parameters specified, but the SnapRef node isn't available on this backend");
            }
            if (!Weights.TryGetValue(version, out SnapRefWeights weights))
            {
                throw new SwarmUserErrorException($"Unknown SnapRef model '{version}'");
            }
            if (weights.Moss)
            {
                if (!g.IsMossImage())
                {
                    throw new SwarmUserErrorException($"SnapRef '{weights.Label}' only works with MOSS Image models. For Anima, pick one of the Anima SnapRef models.");
                }
            }
            else if (!g.IsAnima())
            {
                throw new SwarmUserErrorException(g.IsMossImage() ? "This SnapRef model is for Anima. For MOSS Image, pick one of the Moss SnapRef models." : "SnapRef only works with Anima and MOSS Image models");
            }
            if (!g.UserInput.TryGet(T2IParamTypes.PromptImages, out List<Image> references) || references.Count == 0)
            {
                throw new SwarmUserErrorException("SnapRef is enabled, but there is no image in the prompt box to use as the reference");
            }
            if (weights.Moss)
            {
                AddMoss(g, weights, references);
                return;
            }
            if (g.UserInput.TryGet(SkipLayer, out bool animaSkipLayer) && !animaSkipLayer)
            {
                throw new SwarmUserErrorException("SnapRef Skip Layer Guidance is for MOSS Image: SnapRef for Anima doesn't use it");
            }
            if (g.UserInput.TryGet(Background, out string animaBackground) && animaBackground != "auto")
            {
                throw new SwarmUserErrorException("SnapRef Background is for MOSS Image: SnapRef for Anima reads the whole picture");
            }
            string mode = g.UserInput.Get(Mode, "cs");
            if (mode == "style" && !weights.HasStyleMode)
            {
                throw new SwarmUserErrorException($"SnapRef Style mode needs the 'v3' or 'v2s-pre1' model, '{version}' has no Style mode");
            }
            bool mix = mode == "mix";
            bool twoCharacters = g.UserInput.Get(TwoCharacters, false);
            int characterImages = Math.Clamp(g.UserInput.Get(MixCharacterImages, 1), 1, 2);
            if (twoCharacters)
            {
                if (!weights.HasTwoCharacters)
                {
                    throw new SwarmUserErrorException($"SnapRef Two Characters needs the 'v3' model, '{version}' has no 2-character branch");
                }
                if (mode == "style")
                {
                    throw new SwarmUserErrorException("SnapRef Two Characters reads characters, and Style mode takes none from the images. Turn Two Characters off, or pick another mode.");
                }
                if (mix && g.UserInput.TryGet(MixCharacterImages, out int setCharacterImages) && setCharacterImages != 2)
                {
                    throw new SwarmUserErrorException("SnapRef Mix Character Images doesn't apply with Two Characters, where the first two images are the two characters. Set it back to 2, or turn Two Characters off.");
                }
                if (!mix && references.Count > 2)
                {
                    throw new SwarmUserErrorException($"SnapRef Two Characters reads one image per character, two at most, but the prompt box has {references.Count}. Several images of the same character work only with Two Characters off.");
                }
                characterImages = 2;
            }
            if (mix)
            {
                if (!g.Features.Contains(MixFeatureID))
                {
                    throw new SwarmUserErrorException("SnapRef Mix mode needs the SnapRef (Mix) node, which this backend doesn't have. Update the SnapRef node (or the backend).");
                }
                if (references.Count > characterImages && g.UserInput.Get(StyleStrength, 1) > 0 && !weights.HasStyleMode)
                {
                    throw new SwarmUserErrorException($"SnapRef Mix mode's style images need the 'v3' or 'v2s-pre1' model, '{version}' has no Style mode");
                }
                if (g.UserInput.Get(RefCaption, "") != "" || g.UserInput.Get(RefMegapixels, 1) != 1)
                {
                    throw new SwarmUserErrorException("SnapRef Caption and SnapRef Megapixels don't apply in Mix mode, which reads every image at 1 megapixel with no caption. Clear the caption and set Megapixels to 1.");
                }
            }
            EmbedForReuse(g, references, mix ? 1 : g.UserInput.Get(RefMegapixels, 1), mix ? (characterImages == 2 ? 4 : 3) : twoCharacters ? 2 : MaxReferences, false);
            HidePromptImages(g);
            double strength = g.UserInput.Get(Strength, 1);
            double styleStrength = g.UserInput.Get(StyleStrength, 1);
            if (strength <= 0 && (!mix || styleStrength <= 0))
            {
                return;
            }
            EnsureWeights(g, weights);
            string snapRefNode;
            if (mix)
            {
                // SnapRef (Mix): the first images are the character (with Two Characters, the two characters), up to two after them the style; a side of strength 0 is left out by the node
                JObject mixInputs = new()
                {
                    ["model"] = g.CurrentModel.Path,
                    ["clip"] = g.CurrentTextEnc.Path,
                    ["vae"] = g.CurrentVae.Path,
                    ["adapter"] = weights.FileName,
                    ["character_mode"] = g.UserInput.Get(MixCharacterMode, "char") == "cs" ? "Character & Style" : "Character",
                    ["character_strength"] = strength,
                    ["style_strength"] = styleStrength,
                    ["fidelity"] = g.UserInput.Get(Fidelity, 1)
                };
                if (twoCharacters)
                {
                    mixInputs["two_characters"] = true;
                }
                string[] sockets = characterImages == 2 ? ["character", "character_2", "style", "style_2"] : ["character", "style", "style_2"];
                for (int i = 0; i < Math.Min(references.Count, sockets.Length); i++)
                {
                    // Not resized to the generation size, the node does its own aspect-preserving shrink
                    mixInputs[sockets[i]] = g.LoadImage(references[i], "${promptimages." + i + "}", false).Path;
                }
                snapRefNode = g.CreateNode("SnapRefMixSockets", mixInputs);
                g.CurrentModel = g.CurrentModel.WithPath([snapRefNode, 0]);
                return;
            }
            JObject inputs = new()
            {
                ["model"] = g.CurrentModel.Path,
                ["clip"] = g.CurrentTextEnc.Path,
                ["vae"] = g.CurrentVae.Path,
                ["adapter"] = weights.FileName,
                ["mode"] = mode,
                ["ref_in_uncond"] = false,
                ["ref_megapixels"] = g.UserInput.Get(RefMegapixels, 1),
                ["ref_caption"] = g.UserInput.Get(RefCaption, ""),
                ["fidelity"] = g.UserInput.Get(Fidelity, 1)
            };
            if (twoCharacters)
            {
                inputs["two_characters"] = true;
            }
            for (int i = 0; i < Math.Min(references.Count, MaxReferences); i++)
            {
                // Not resized to the generation size, the node does its own aspect-preserving shrink
                WGNodeData referenceImage = g.LoadImage(references[i], "${promptimages." + i + "}", false);
                inputs[i == 0 ? "image" : $"image_{i + 1}"] = referenceImage.Path;
                inputs[$"weight_{i + 1}"] = strength;
            }
            snapRefNode = g.CreateNode("SnapRef", inputs);
            g.CurrentModel = g.CurrentModel.WithPath([snapRefNode, 0]);
        }, -9.5);
    }

    /// <summary>The generator's view of the input without the prompt images, which SnapRef consumes. The original input still has to fill '${promptimages.0}' tags and the metadata.</summary>
    public static void HidePromptImages(WorkflowGenerator g)
    {
        T2IParamInput withoutPromptImages = g.UserInput.Clone();
        withoutPromptImages.ExtraMeta = g.UserInput.ExtraMeta;
        withoutPromptImages.ParamsQueried = g.UserInput.ParamsQueried;
        withoutPromptImages.Remove(T2IParamTypes.PromptImages);
        g.UserInput = withoutPromptImages;
    }

    /// <summary>Downloads <paramref name="weights"/> into the first LoRA folder unless a LoRA folder has them.</summary>
    public static void EnsureWeights(WorkflowGenerator g, SnapRefWeights weights)
    {
        string[] loraFolders = Program.ServerSettings.Paths.SDLoraFolder.Split(';');
        if (!loraFolders.Any(folder => File.Exists(Utilities.CombinePathWithAbsolute(Program.ServerSettings.Paths.ActualModelRoot, folder, weights.FileName))))
        {
            g.DownloadModel(weights.FileName, Utilities.CombinePathWithAbsolute(Program.ServerSettings.Paths.ActualModelRoot, loraFolders[0], weights.FileName), weights.Url, weights.Hash);
        }
    }

    /// <summary>SnapRef Moss: the SnapRef Moss (Advanced) node on the MOSS Image model, with up to <see cref="MaxMossReferences"/> prompt images, each with its transparency as the mask. v4 reads them as the character, as the style, or as both by SnapRef Mode, as Anima's SnapRef does.</summary>
    public static void AddMoss(WorkflowGenerator g, SnapRefWeights weights, List<Image> references)
    {
        if (!g.Features.Contains(MossFeatureID))
        {
            throw new SwarmUserErrorException("SnapRef Moss needs the SnapRef Moss (Advanced) node, which this backend doesn't have. Update the SnapRef extension (or the backend).");
        }
        if (g.UserInput.Get(SkipLayer, true) && !g.Features.Contains(SkipLayerFeatureID))
        {
            throw new SwarmUserErrorException("SnapRef Skip Layer Guidance needs ComfyUI's SkipLayerGuidanceDiTSimple node, which this backend doesn't have. Update the backend, or turn SnapRef Skip Layer Guidance off.");
        }
        if (g.UserInput.Get(RefCaption, "") != "" || g.UserInput.Get(RefMegapixels, 1) != 1)
        {
            throw new SwarmUserErrorException("SnapRef Caption and SnapRef Megapixels are Anima's: SnapRef Moss reads every picture at up to 0.5 megapixels, with no caption. Clear the caption and set Megapixels to 1.");
        }
        string mode = g.UserInput.Get(Mode, "cs");
        bool twoCharacters = g.UserInput.Get(TwoCharacters, false);
        int characterImages = Math.Clamp(g.UserInput.Get(MixCharacterImages, 1), 1, 2);
        if (weights.MossV4)
        {
            if (!g.Features.Contains(MossV4FeatureID))
            {
                throw new SwarmUserErrorException($"SnapRef '{weights.Label}' needs version 4 of the SnapRef Moss node, and this backend's is older: it would read these weights wrong, without an error. Update the SnapRef extension (or the backend), or pick 'Moss PRE1 (MOSS Image)'.");
            }
            if (mode == "style" && twoCharacters)
            {
                throw new SwarmUserErrorException("SnapRef Two Characters reads characters, and Style mode takes none from the pictures. Turn Two Characters off, or pick another mode.");
            }
            if (twoCharacters)
            {
                // the node's group branch starts at two character pictures: with one, it would read that single character and ignore the switch
                if (references.Count < 2)
                {
                    throw new SwarmUserErrorException($"SnapRef Two Characters needs a picture for every character, two to four, one per person, but the prompt box has {references.Count}. Several pictures of the same character work only with Two Characters off.");
                }
                if (mode == "mix")
                {
                    if (g.UserInput.TryGet(MixCharacterImages, out int setCharacterImages) && setCharacterImages != 2)
                    {
                        throw new SwarmUserErrorException("SnapRef Mix Character Images doesn't apply with Two Characters, where the first two images are the two characters. Set it back to 2, or turn Two Characters off.");
                    }
                    characterImages = 2;
                }
            }
        }
        else
        {
            if (twoCharacters)
            {
                throw new SwarmUserErrorException($"SnapRef Two Characters needs the 'v3' or a 'Moss v4' model: '{weights.Label}' reads pictures of one character. Turn Two Characters off.");
            }
            if (mode != "cs")
            {
                throw new SwarmUserErrorException($"SnapRef '{weights.Label}' has one mode: it takes the character from the pictures. Set SnapRef Mode to 'Character & Style', or pick 'Moss v4' for the other modes.");
            }
        }
        string background = g.UserInput.Get(Background, "auto");
        EmbedForReuse(g, references, 0.5, MaxMossReferences, true);
        HidePromptImages(g);
        double strength = g.UserInput.Get(Strength, 1);
        if (strength <= 0)
        {
            return;
        }
        EnsureWeights(g, weights);
        string isnetis = Utilities.CombinePathWithAbsolute(Program.ServerSettings.Paths.ActualModelRoot, "background_removal", IsnetisFile);
        // only the character read uses the background: a style read uses the whole picture
        if (mode != "style" && background != "keep" && !File.Exists(isnetis))
        {
            g.DownloadModel(IsnetisFile, isnetis, IsnetisUrl, IsnetisHash);
        }
        JObject inputs = new()
        {
            ["model"] = g.CurrentModel.Path,
            ["vae"] = g.CurrentVae.Path,
            // the node finds its weights in the LoRA folder under this name
            ["adapter"] = $"loras/{weights.FileName}",
            ["strength"] = strength,
            ["fidelity"] = g.UserInput.Get(Fidelity, 1),
            ["background"] = background
        };
        for (int i = 0; i < Math.Min(references.Count, MaxMossReferences); i++)
        {
            // Not resized to the generation size, the node fits each picture to 0.5 megapixels itself; output 1 is the picture's transparency as Load Image's mask
            WGNodeData referenceImage = g.LoadImage(references[i], "${promptimages." + i + "}", false);
            inputs[$"image_{i + 1}"] = referenceImage.Path;
            inputs[$"mask_{i + 1}"] = new JArray(referenceImage.Path[0], 1);
            inputs[$"weight_{i + 1}"] = 1.0;
        }
        if (weights.MossV4)
        {
            // never the node's own default, Auto, which follows the file: Style for v4
            inputs["mode"] = mode switch { "char" => "Character", "style" => "Style", "mix" => "Mix", _ => "Character & Style" };
            if (mode == "cs" || mode == "mix")
            {
                // from node 4.1 the character read and the style read have a strength each; a style_share of 0 or more would override both
                inputs["style_share"] = -1;
                inputs["character_strength"] = g.UserInput.Get(CharacterStrength, 1);
                inputs["style_strength"] = g.UserInput.Get(StyleStrength, 1);
            }
            if (mode == "mix")
            {
                // the first pictures are the character (with Two Characters, two characters), the rest the style; 'cs' gives the character pictures to the style read too
                string role = g.UserInput.Get(MixCharacterMode, "char") == "cs" ? "cs" : "char";
                inputs["mix_roles"] = string.Join(",", Enumerable.Range(1, MaxMossReferences).Select(i => i <= characterImages ? role : "style"));
            }
            if (twoCharacters)
            {
                inputs["multi_character"] = true;
            }
        }
        string node = g.CreateNode("SnapRefMossAdvanced", inputs);
        g.CurrentModel = g.CurrentModel.WithPath([node, 0]);
        if (g.UserInput.Get(SkipLayer, true))
        {
            // the negative pass without block 22 on every step, as upstream's workflows sample with it
            string slg = g.CreateNode("SkipLayerGuidanceDiTSimple", new JObject()
            {
                ["model"] = g.CurrentModel.Path,
                ["double_layers"] = "",
                ["single_layers"] = MossSkipLayers,
                ["start_percent"] = 0.0,
                ["end_percent"] = 1.0
            });
            g.CurrentModel = g.CurrentModel.WithPath([slg, 0]);
        }
    }

    /// <summary>With SnapRef Embed References on, puts shrunk copies of the first <paramref name="count"/> references in the image metadata, for Assets/snapref.js to bring back on 'Reuse Parameters'.
    /// <paramref name="keepAlpha"/> keeps transparency (as PNG), which SnapRef Moss reads as the character's mask.</summary>
    public static void EmbedForReuse(WorkflowGenerator g, List<Image> references, double megapixels, int count, bool keepAlpha)
    {
        if (!g.UserInput.Get(EmbedReferences, false))
        {
            return;
        }
        string format = g.UserInput.Get(T2IParamTypes.ImageFormat, g.UserInput.SourceSession?.User?.Settings?.FileFormat?.ImageFormat ?? "PNG");
        // JPEG keeps metadata in one EXIF segment of at most 64 KB, and ImageMagick silently drops a profile that doesn't fit; PNG text chunks and WEBP's EXIF chunk have no such limit
        if (format.StartsWith("JPG"))
        {
            throw new SwarmUserErrorException($"SnapRef Embed References can't save the references in JPG images, whose metadata holds at most 64 KB. Switch the image format to PNG or WEBP, or turn embedding off");
        }
        g.UserInput.ExtraMeta[EmbeddedReferencesKey] = references.Take(count).Select(img => ShrinkForEmbedding(img, megapixels, keepAlpha)).ToList();
    }

    /// <summary>Returns a data URL of the image, shrunk the way the SnapRef node shrinks a reference (to the megapixel area, aspect kept, sides floored to multiples of 16, never enlarged).
    /// Being already that size, the copy is used as is when it comes back as a reference. JPEG, or PNG when <paramref name="keepAlpha"/> and the image has transparency.</summary>
    public static string ShrinkForEmbedding(ImageFile image, double megapixels, bool keepAlpha = false)
    {
        using IMagickImage<ushort> img = image.ToMagick.Clone();
        double scale = Math.Min(1.0, Math.Sqrt(megapixels * 1024 * 1024 / ((double)img.Width * img.Height)));
        uint width = (uint)Math.Max(16, (int)(img.Width * scale) / 16 * 16);
        uint height = (uint)Math.Max(16, (int)(img.Height * scale) / 16 * 16);
        if (width != img.Width || height != img.Height)
        {
            img.Resize(new MagickGeometry(width, height) { IgnoreAspectRatio = true });
        }
        img.ResetPage();
        img.Strip();
        if (keepAlpha && img.HasAlpha)
        {
            return $"data:image/png;base64,{Convert.ToBase64String(ImageFile.MagickImageToPngBytes(img))}";
        }
        img.Quality = 90;
        return $"data:image/jpeg;base64,{Convert.ToBase64String(img.ToByteArray(MagickFormat.Jpeg))}";
    }
}
