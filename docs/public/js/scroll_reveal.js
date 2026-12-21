// Reveals sections as they scroll into view.
//
// `js-reveal` is set on <html> from the page head so the initial hidden state is
// applied before first paint. It is removed again here whenever the effect must
// not run (reduced motion, or no IntersectionObserver), which leaves every
// `.reveal` element visible with no transition.
(function () {
    const root = document.documentElement;
    const targets = document.querySelectorAll(".reveal");

    if (targets.length === 0) {
        root.classList.remove("js-reveal");
        return;
    }

    const prefersReducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

    if (prefersReducedMotion || !("IntersectionObserver" in window)) {
        root.classList.remove("js-reveal");
        return;
    }

    const observer = new IntersectionObserver(
        (entries) => {
            entries.forEach((entry) => {
                if (!entry.isIntersecting) {
                    return;
                }

                entry.target.classList.add("is-visible");
                observer.unobserve(entry.target);
            });
        },
        {
            rootMargin: "0px 0px -8% 0px",
            threshold: 0.05
        }
    );

    targets.forEach((target) => observer.observe(target));
})();
