// Drives the Before / After code panel.
//
// The panel is laid out at the height of the "before" state and never changes
// size, so dragging the range input can only ever move content inside it.
// Every line carries the step at which it is removed, added, dedented or
// rewritten; the benefit list carries the step that produces it.
(function () {
    const panel = document.querySelector("[data-diff]");

    if (!panel) {
        return;
    }

    const range = panel.querySelector("[data-diff-range]");
    const label = panel.querySelector("[data-diff-label]");
    const lines = Array.from(panel.querySelectorAll(".dl"));
    const benefits = Array.from(panel.querySelectorAll("[data-diff-benefit]"));

    if (!range) {
        return;
    }

    const steps = ["Before", "Routes", "Exceptions", "Responses", "After"];
    const max = Number(range.max);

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

            // Whatever the next drag step takes away is marked first.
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
    }

    // Reduced motion gets the end state straight away, with no transitions.
    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
        range.value = String(max);
    }

    apply(Number(range.value));
    range.addEventListener("input", () => apply(Number(range.value)));
})();
