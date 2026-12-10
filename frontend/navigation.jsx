import React, { useEffect, useState } from "react";
import { createRoot } from "react-dom/client";
import { AnimatePresence, animate, motion, stagger, useReducedMotion } from "framer-motion";

function NavigationMotion() {
    const [loading, setLoading] = useState(false);
    const reducedMotion = useReducedMotion();

    useEffect(() => {
        let progressTimeout;
        const main = document.querySelector("#main-content");
        if (main && !reducedMotion) {
            animate(main, { opacity: [0, 1], y: [8, 0] }, {
                duration: 0.32,
                ease: [0.22, 1, 0.36, 1]
            });
            const links = document.querySelectorAll(".workspace-nav .nav-item");
            if (links.length) {
                animate(links, { opacity: [0, 1], y: [-3, 0] }, {
                    duration: 0.24,
                    delay: stagger(0.025),
                    ease: [0.22, 1, 0.36, 1]
                });
            }
        }

        const onClick = event => {
            if (event.defaultPrevented || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey || !(event.target instanceof Element)) return;
            const link = event.target.closest("a[href]");
            if (!link || link.hasAttribute("download") || (link.target && link.target !== "_self")) return;
            const url = new URL(link.href, location.href);
            if (url.origin !== location.origin || (url.pathname === location.pathname && url.search === location.search)) return;
            setLoading(true);
            clearTimeout(progressTimeout);
            progressTimeout = setTimeout(() => setLoading(false), 8000);
        };
        const onPageShow = () => {
            clearTimeout(progressTimeout);
            setLoading(false);
        };
        document.addEventListener("click", onClick);
        window.addEventListener("pageshow", onPageShow);
        return () => {
            document.removeEventListener("click", onClick);
            window.removeEventListener("pageshow", onPageShow);
            clearTimeout(progressTimeout);
        };
    }, [reducedMotion]);

    return <AnimatePresence>
        {loading && <motion.div
            className="navigation-progress"
            layout
            initial={reducedMotion ? false : { opacity: 0, scaleX: 0.05 }}
            animate={{ opacity: 1, scaleX: 0.8 }}
            exit={{ opacity: 0, scaleX: 1 }}
            transition={{ duration: reducedMotion ? 0 : 0.45, ease: [0.22, 1, 0.36, 1] }}
        />}
    </AnimatePresence>;
}

const root = document.getElementById("navigation-motion");
if (root) createRoot(root).render(<NavigationMotion />);
