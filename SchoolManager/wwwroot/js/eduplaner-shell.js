(function () {
    function currentPath() {
        return (window.location.pathname || '/').replace(/\/+$/, '') || '/';
    }

    function markActiveNav() {
        var path = currentPath().toLowerCase();
        var links = document.querySelectorAll('.nav-sidebar .nav-link[href]');
        var best = null;
        var bestLen = -1;
        links.forEach(function (link) {
            var href = (link.getAttribute('href') || '').split('?')[0].replace(/\/+$/, '') || '/';
            if (href === '#' || href === '') return;
            var cmp = href.toLowerCase();
            if (path === cmp || (cmp !== '/' && path.indexOf(cmp) === 0)) {
                if (cmp.length > bestLen) {
                    best = link;
                    bestLen = cmp.length;
                }
            }
        });
        if (!best) return;
        best.classList.add('active');
        var tree = best.closest('.nav-treeview');
        if (tree) {
            var parentItem = tree.closest('.nav-item');
            if (parentItem) {
                parentItem.classList.add('menu-open');
                var parentLink = parentItem.querySelector(':scope > .nav-link');
                if (parentLink) parentLink.classList.add('active');
            }
        }
    }

    function tooltipsForCollapsed() {
        document.querySelectorAll('.nav-sidebar .nav-link').forEach(function (link) {
            var text = (link.querySelector('p') || link).textContent.trim();
            if (text) link.setAttribute('title', text);
        });
    }

    function syncThemeIcon() {
        var btn = document.getElementById('epThemeToggle');
        if (!btn) return;
        var icon = btn.querySelector('i');
        if (!icon) return;
        var dark = document.documentElement.getAttribute('data-theme') === 'dark';
        icon.classList.remove('fa-moon', 'fa-sun');
        icon.classList.add(dark ? 'fa-sun' : 'fa-moon');
        btn.setAttribute('title', dark ? 'Cambiar a modo claro' : 'Cambiar a modo oscuro');
        btn.setAttribute('aria-label', btn.getAttribute('title'));
    }

    function bindThemeToggle() {
        var btn = document.getElementById('epThemeToggle');
        if (!btn) return;
        syncThemeIcon();
        btn.addEventListener('click', function (e) {
            e.preventDefault();
            var dark = document.documentElement.getAttribute('data-theme') === 'dark';
            if (dark) {
                document.documentElement.removeAttribute('data-theme');
                localStorage.setItem('ep-theme', 'light');
            } else {
                document.documentElement.setAttribute('data-theme', 'dark');
                localStorage.setItem('ep-theme', 'dark');
            }
            syncThemeIcon();
        });
    }

    document.addEventListener('DOMContentLoaded', function () {
        markActiveNav();
        tooltipsForCollapsed();
        bindThemeToggle();
    });
})();
