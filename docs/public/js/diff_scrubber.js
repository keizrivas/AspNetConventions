// Drives the Before / After code panel.
//
// The panel is laid out at the height of the "before" state and never changes
// size, so dragging the range input can only ever move content inside it.
// Every line carries the step at which it is removed, added, dedented or
// rewritten; the benefit list carries the step that produces it.
//
// The play button walks the same steps on a timer. It is the same state as the
// slider throughout, so either control can take over from the other.
(function () {
    const panel = document.querySelector("[data-diff]");

    if (!panel) {
        return;
    }

    const range = panel.querySelector("[data-diff-range]");
    const label = panel.querySelector("[data-diff-label]");
    const playButton = panel.querySelector("[data-diff-play]");
    const playLabel = panel.querySelector("[data-diff-play-label]");
    const lines = Array.from(panel.querySelectorAll(".dl"));
    const benefits = Array.from(panel.querySelectorAll("[data-diff-benefit]"));

    if (!range) {
        return;
    }

    const steps = ["Before", "Routes", "Exceptions", "Responses", "After"];
    const max = Number(range.max);
    const stepDuration = 1000;

    const prefersReducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

    let timers = [];
    let isPlaying = false;

    function apply(step) {
        lines.forEach((line) => {
            const remove = Number(line.dataset.remove || 0);
            const add = Number(line.dataset.add || 0);
            const dedent = Number(line.dataset.dedent || 0);
            const swap = Number(line.dataset.swap || 0);

            const gone = (remove > 0 && step >= remove) || (add > 0 && step < add);

            line.classList.toggle("is-gone", gone);
            line.classList.toggle("is-dedented", dedent > 0 && step >= dedent);
            line.classList.toggle("is-swapped", swap > 0 && step >= swap);

            // Whatever the next step takes away is marked first.
            line.classList.toggle(
                "is-doomed",
                !gone && (remove === step + 1 || swap === step + 1)
            );
        });

        benefits.forEach((benefit) => {
            benefit.classList.toggle("is-lit", step >= Number(benefit.dataset.diffBenefit));
        });

        if (label) {
            label.textContent = steps[step] || "";
        }

        range.setAttribute("aria-valuetext", `${steps[step]} — step ${step} of ${max}`);

        if (!isPlaying) {
            setPlayState(step >= max ? "done" : "idle");
        }
    }

    function setPlayState(state) {
        if (!playButton) {
            return;
        }

        playButton.dataset.state = state;

        const text = state === "done" ? "Reset" : state === "playing" ? "Playing" : "Play";

        if (playLabel) {
            playLabel.textContent = text;
        }

        playButton.setAttribute(
            "aria-label",
            state === "done"
                ? "Reset the panel to the original code"
                : "Apply the conventions step by step"
        );
    }

    function setStep(step) {
        range.value = String(step);
        apply(step);
    }

    function stop() {
        timers.forEach(clearTimeout);
        timers = [];
        isPlaying = false;
    }

    function play() {
        stop();

        // Reduced motion gets the end state rather than a timed walk.
        if (prefersReducedMotion) {
            setStep(max);
            return;
        }

        setStep(0);
        isPlaying = true;
        setPlayState("playing");

        for (let step = 1; step <= max; step += 1) {
            timers.push(
                setTimeout(() => {
                    if (step === max) {
                        isPlaying = false;
                    }

                    setStep(step);
                }, step * stepDuration)
            );
        }
    }

    if (playButton) {
        playButton.addEventListener("click", () => {
            if (playButton.dataset.state === "playing") {
                return;
            }

            if (playButton.dataset.state === "done") {
                stop();
                setStep(0);
                return;
            }

            play();
        });
    }

    // Taking hold of the slider hands control back to the reader.
    range.addEventListener("input", () => {
        stop();
        apply(Number(range.value));
    });

    if (prefersReducedMotion) {
        range.value = String(max);
    }

    apply(Number(range.value));
})();
