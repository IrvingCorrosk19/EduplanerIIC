(function (global) {
    function dtLang(empty) {
        return {
            zeroRecords: empty || "Sin registros",
            emptyTable: empty || "Sin registros",
            info: "",
            infoEmpty: "",
            infoFiltered: "",
            paginate: { first: "«", last: "»", next: "›", previous: "‹" }
        };
    }

    function bindDrawer(ids) {
        var $drawer = function () { return $(ids.drawer); };
        var $scrim = function () { return $(ids.scrim); };
        var trigger = null;

        function focusables() {
            return $drawer().find("a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex='-1'])").filter(":visible");
        }

        function open(opts) {
            opts = opts || {};
            trigger = document.activeElement;
            var isEdit = !!opts.edit;
            if (ids.title) $(ids.title).text(opts.title || (isEdit ? "Editar" : "Nuevo"));
            if (ids.create) $(ids.create).toggleClass("d-none", isEdit).text(opts.createLabel || "Crear");
            if (ids.update) $(ids.update).toggleClass("d-none", !isEdit).text(opts.updateLabel || "Guardar cambios");
            $drawer().addClass("is-open").attr("aria-hidden", "false");
            $scrim().addClass("is-on").prop("hidden", false);
            setTimeout(function () {
                var first = $drawer().find("input:visible, select:visible, textarea:visible").first();
                if (first.length) first.trigger("focus");
                else $drawer().find("button").first().trigger("focus");
            }, 30);
        }

        function close() {
            $drawer().removeClass("is-open").attr("aria-hidden", "true");
            $scrim().removeClass("is-on").prop("hidden", true);
            if (trigger && typeof trigger.focus === "function") trigger.focus();
        }

        $(ids.close).on("click", close);
        $scrim().on("click", close);
        $(document).on("keydown.ksCrud-" + ids.drawer.replace(/[^a-z]/gi, ""), function (e) {
            if (!$drawer().hasClass("is-open")) return;
            if (e.key === "Escape") { e.preventDefault(); close(); return; }
            if (e.key !== "Tab") return;
            var items = focusables();
            if (!items.length) return;
            var first = items[0];
            var last = items[items.length - 1];
            if (e.shiftKey && document.activeElement === first) { e.preventDefault(); last.focus(); }
            else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus(); }
        });

        return { open: open, close: close };
    }

    $(function () {
        $(".ks-crud table.dataTable, .ks-dir table.dataTable").each(function () {
            if ($.fn.dataTable && $.fn.DataTable.isDataTable(this)) {
                $(this).DataTable().columns.adjust();
            }
        });
    });

    function applyCompactColumns(table, hideWhenNarrow) {
        if (!table || typeof table.column !== "function") return;
        var compact = window.innerWidth < 768;
        (hideWhenNarrow || []).forEach(function (i) {
            try { table.column(i).visible(!compact, false); } catch (e) {}
        });
        table.columns.adjust().draw(false);
    }

    function bindCompactColumns(table, hideWhenNarrow) {
        applyCompactColumns(table, hideWhenNarrow);
        var timer = null;
        $(window).on("resize.ksCompact-" + (table.table().node().id || "t"), function () {
            clearTimeout(timer);
            timer = setTimeout(function () { applyCompactColumns(table, hideWhenNarrow); }, 140);
        });
    }

    $(function () {
        document.querySelectorAll(".ks-row-menu [data-bs-toggle='dropdown']").forEach(function (btn) {
            btn.setAttribute("data-bs-display", "static");
        });
        $(document).on("shown.bs.dropdown", ".ks-row-menu", function () {
            var menu = this.querySelector(".dropdown-menu");
            var btn = this.querySelector("[data-bs-toggle='dropdown']");
            if (!menu || !btn) return;
            var r = btn.getBoundingClientRect();
            menu.style.position = "fixed";
            menu.style.top = Math.round(r.bottom + 4) + "px";
            menu.style.left = Math.max(8, Math.round(r.right - menu.offsetWidth)) + "px";
            menu.style.right = "auto";
            menu.style.zIndex = "1080";
        });
    });

    global.KsCrud = {
        dtLang: dtLang,
        bindDrawer: bindDrawer,
        applyCompactColumns: applyCompactColumns,
        bindCompactColumns: bindCompactColumns
    };
    if (global.KsCatalog && global.KsCatalog.dtLang) {
        global.KsCrud.dtLang = global.KsCatalog.dtLang;
        global.KsCrud.actionsHtml = global.KsCatalog.actionsHtml;
    }
})(window);
