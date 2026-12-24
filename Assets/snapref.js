// SnapRef: parameters that don't apply to the chosen model and mode are hidden, and not sent.
// The Mix parameters show while SnapRef Mode is Mix, with the weights that have modes: Anima's, and Moss v4's, where
// Mix Character Mode and Mix Character Images set each picture's role. Style Strength is Anima's own in Mix mode; with
// Moss v4 it is the strength of the style read, next to Character Strength's, in 'Character & Style' and Mix mode.
// Moss v4 has Anima's modes; Moss PRE1 has one, so Mode is hidden with it, and neither has a caption or megapixels. SnapRef
// Background and Skip Layer Guidance are MOSS Image's; a style read uses the whole picture, so Background leaves in Style
// mode. Two Characters is outside Style mode; with it on, the first two images are the characters, so Mix Character Images
// doesn't apply.
const snapRefRules = [
    { params: ['snaprefstylestrength'], show: s => s.v4 ? (s.mode == 'cs' || s.mode == 'mix') : (!s.moss && s.mode == 'mix') },
    { params: ['snaprefmixcharactermode'], show: s => s.modes && s.mode == 'mix' },
    { params: ['snaprefmixcharacterimages'], show: s => s.modes && s.mode == 'mix' && !s.two },
    { params: ['snaprefcharacterstrength'], show: s => s.v4 && (s.mode == 'cs' || s.mode == 'mix') },
    { params: ['snaprefmode'], show: s => s.modes },
    { params: ['snaprefcaption', 'snaprefmegapixels'], show: s => !s.moss },
    { params: ['snapreftwocharacters'], show: s => s.modes && s.mode != 'style' },
    { params: ['snaprefbackground'], show: s => s.moss && !(s.v4 && s.mode == 'style') },
    { params: ['snaprefskiplayerguidance'], show: s => s.moss }
];

function snapRefState() {
    let model = document.getElementById('input_snaprefmodel');
    let mode = document.getElementById('input_snaprefmode');
    let two = document.getElementById('input_snapreftwocharacters');
    let version = model ? `${getInputVal(model)}` : '';
    let moss = version.startsWith('moss'), v4 = version.startsWith('moss-v4');
    return { moss, v4, modes: !moss || v4, mode: mode ? getInputVal(mode) : null, two: !!two && getInputVal(two) === true };
}

/** Each rule's parameter boxes, and whether they show. */
function snapRefBoxes() {
    let state = snapRefState();
    return snapRefRules.map(rule => [rule.show(state), rule.params.map(id => document.getElementById(`input_${id}`)).filter(e => e).map(e => findParentOfClass(e, 'auto-input')).filter(b => b)]);
}

/** Before SwarmUI's pass: hidden boxes are marked so that SwarmUI leaves their display alone. */
function snapRefVisibility() {
    for (let [show, boxes] of snapRefBoxes()) {
        for (let box of boxes) {
            if (show) {
                // back to SwarmUI's own rules (advanced, feature flags, filter)
                if (box.dataset.visible_controlled) {
                    delete box.dataset.visible_controlled;
                    box.style.display = '';
                }
            }
            else {
                box.style.display = 'none';
                box.dataset.visible_controlled = 'true';
            }
        }
    }
}

// SwarmUI recomputes every parameter's visibility here (after a build, a backend change, a filter or the advanced
// toggle), and leaves alone any box marked visible_controlled
let snapRefHideUnsupportable = hideUnsupportableParams;
hideUnsupportableParams = function (...args) {
    snapRefVisibility();
    let result = snapRefHideUnsupportable(...args);
    // after it, as it sets every box's disabled flag: a disabled parameter isn't sent, so it stays out of the metadata
    for (let [show, boxes] of snapRefBoxes()) {
        if (!show) {
            for (let box of boxes) {
                box.dataset.disabled = 'true';
            }
        }
    }
    return result;
};

postParamBuildSteps.push(() => {
    for (let id of ['snaprefmode', 'snaprefmodel', 'snapreftwocharacters']) {
        let input = document.getElementById(`input_${id}`);
        if (input && !input.dataset.snaprefListener) {
            input.dataset.snaprefListener = 'true';
            input.addEventListener('change', () => scheduleParamUnsupportUpdate());
        }
    }
    snapRefVisibility();
});

// SnapRef: brings back reference images embedded by 'SnapRef Embed References'.
// They are stored as image data URLs (JPEG, or PNG when transparency matters) in sui_extra_data.snapref_references.
(() => {
    let snapRefKey = 'snapref_references';

    function readSnapRefReferences(metadata) {
        try {
            let data = JSON.parse(interpretMetadata(metadata));
            let refs = data && data.sui_extra_data ? data.sui_extra_data[snapRefKey] : null;
            return Array.isArray(refs) ? refs.filter(ref => typeof ref == 'string' && ref.startsWith('data:image/')) : null;
        }
        catch (e) {
            return null;
        }
    }

    // 'Reuse Parameters': after the normal reuse, replace the prompt box images with the embedded references
    let originalReuse = copy_current_image_params;
    copy_current_image_params = function(...args) {
        let refs = currentMetadataVal ? readSnapRefReferences(currentMetadataVal) : null;
        let result = originalReuse.apply(this, args);
        if (refs && refs.length > 0) {
            clearPromptImages(false);
            refs.forEach((ref, i) => imagePromptAddImageData(ref, ref.substring(5, ref.indexOf(';')), ref, `snapref_reference_${i + 1}.${ref.startsWith('data:image/png') ? 'png' : 'jpg'}`));
        }
        return result;
    };

    // Metadata view: show a count instead of the base64 data
    let originalFormatEntries = getFormattedMetadataEntries;
    getFormattedMetadataEntries = function(metadata, ...rest) {
        let refs = metadata ? readSnapRefReferences(metadata) : null;
        if (refs) {
            let data = JSON.parse(interpretMetadata(metadata));
            data.sui_extra_data[snapRefKey] = `${refs.length} embedded image${refs.length == 1 ? '' : 's'}`;
            metadata = JSON.stringify(data);
        }
        return originalFormatEntries.call(this, metadata, ...rest);
    };
})();
