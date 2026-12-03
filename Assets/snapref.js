// SnapRef: parameters that don't apply to the chosen model and mode are hidden, and not sent.
// Mix-only parameters show while SnapRef Mode is Mix (Anima); SnapRef Background and Skip Layer Guidance only with the
// MOSS Image weights, which have no modes, caption or megapixels.
const snapRefRules = [
    { params: ['snaprefstylestrength', 'snaprefmixcharactermode', 'snaprefmixcharacterimages'], show: s => !s.moss && s.mode == 'mix' },
    { params: ['snaprefmode', 'snaprefcaption', 'snaprefmegapixels'], show: s => !s.moss },
    { params: ['snaprefbackground', 'snaprefskiplayerguidance'], show: s => s.moss }
];

function snapRefState() {
    let model = document.getElementById('input_snaprefmodel');
    let mode = document.getElementById('input_snaprefmode');
    return { moss: !!model && `${getInputVal(model)}`.startsWith('moss'), mode: mode ? getInputVal(mode) : null };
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
    for (let id of ['snaprefmode', 'snaprefmodel']) {
        let input = document.getElementById(`input_${id}`);
        if (input && !input.dataset.snaprefListener) {
            input.dataset.snaprefListener = 'true';
            input.addEventListener('change', () => scheduleParamUnsupportUpdate());
        }
    }
    snapRefVisibility();
});
