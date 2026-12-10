(function () {
    var shell = document.getElementById("ksShell");
    if (!shell) return;

    var scrim = document.getElementById("ksNavScrim");
    var menuBtn = document.getElementById("ksMobileMenu");
    var rail = document.getElementById("ksRail");
    var lastTrigger = null;

    function applyCollapsed() {
        var collapsed = localStorage.getItem("ks-nav-collapsed") === "1";
        shell.classList.toggle("is-collapsed", collapsed);
    }

    function firstNavFocusable() {
        if (!rail) return null;
        return rail.querySelector("a.ks-nav-link, button.ks-nav-cat-label, button.ks-collapse");
    }

    function setNavOpen(open) {
        shell.classList.toggle("nav-open", open);
        if (scrim) {
            scrim.hidden = !open;
            scrim.classList.toggle("is-on", open);
        }
        menuBtn?.setAttribute("aria-expanded", open ? "true" : "false");
        if (open) {
            lastTrigger = document.activeElement;
            var target = firstNavFocusable();
            if (target) setTimeout(function () { target.focus(); }, 0);
        } else if (lastTrigger && typeof lastTrigger.focus === "function") {
            lastTrigger.focus();
            lastTrigger = null;
        }
    }

    document.getElementById("ksCollapse")?.addEventListener("click", function () {
        var next = !shell.classList.contains("is-collapsed");
        shell.classList.toggle("is-collapsed", next);
        localStorage.setItem("ks-nav-collapsed", next ? "1" : "0");
    });

    menuBtn?.addEventListener("click", function () {
        setNavOpen(!shell.classList.contains("nav-open"));
    });

    scrim?.addEventListener("click", function () { setNavOpen(false); });

    document.addEventListener("keydown", function (e) {
        if (e.key === "Escape" && shell.classList.contains("nav-open")) {
            e.preventDefault();
            setNavOpen(false);
        }
    });

    applyCollapsed();

    var path = (window.location.pathname || "/").replace(/\/+$/, "") || "/";
    var links = document.querySelectorAll(".ks-nav-link[href]");
    var best = null;
    var bestLen = -1;
    links.forEach(function (link) {
        var href = (link.getAttribute("href") || "").split("?")[0].replace(/\/+$/, "") || "/";
        if (href === "#" || href === "") return;
        var cmp = href.toLowerCase();
        var p = path.toLowerCase();
        var txt = (link.querySelector(".ks-nav-txt") || link).textContent.trim();
        if (txt) link.setAttribute("title", txt);
        link.removeAttribute("aria-current");
        if (p === cmp || (cmp !== "/" && p.indexOf(cmp) === 0)) {
            if (cmp.length > bestLen) {
                best = link;
                bestLen = cmp.length;
            }
        }
    });
    if (best) {
        best.classList.add("active", "is-on");
        best.setAttribute("aria-current", "page");
        var cat = best.closest(".ks-nav-cat");
        if (cat) cat.classList.add("is-current");
    }

    document.querySelectorAll(".ks-nav-cat[data-ks-collapsible]").forEach(function (cat) {
        var toggle = cat.querySelector(":scope > .ks-nav-cat-label");
        if (!toggle) return;
        var open = cat.classList.contains("is-current");
        cat.classList.toggle("is-open", open);
        toggle.setAttribute("aria-expanded", open ? "true" : "false");
        toggle.addEventListener("click", function () {
            var next = !cat.classList.contains("is-open");
            cat.classList.toggle("is-open", next);
            toggle.setAttribute("aria-expanded", next ? "true" : "false");
        });
    });
})();
