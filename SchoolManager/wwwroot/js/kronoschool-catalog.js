(function (global) {
    var trigger = null;
    var $drawer = function () { return $("#ksCatalogDrawer"); };
    var $scrim = function () { return $("#ksCatalogDrawerScrim"); };

    function focusables() {
        return $drawer().find("a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex='-1'])").filter(":visible");
    }

    function open(opts) {
        trigger = document.activeElement;
        var isEdit = !!opts.edit;
        $("#ksCatalogDrawerTitle").text(opts.title || (isEdit ? "Editar" : "Nuevo"));
        $("#ksCatalogCreate").toggleClass("d-none", isEdit).text(opts.createLabel || "Crear");
        $("#ksCatalogUpdate").toggleClass("d-none", !isEdit).text(opts.updateLabel || "Guardar cambios");
        $("[data-ks-entity]").addClass("d-none");
        $("[data-ks-entity='" + opts.entity + "']").removeClass("d-none");
        $drawer().data("entity", opts.entity).data("id", opts.id || "").addClass("is-open").attr("aria-hidden", "false");
        $scrim().addClass("is-on").prop("hidden", false);
        setTimeout(function () {
            var first = $("[data-ks-entity='" + opts.entity + "']").find("input:visible, select:visible, textarea:visible").first();
            if (first.length) first.trigger("focus");
            else $("#ksCatalogDrawerClose").trigger("focus");
        }, 30);
    }

    function close() {
        $drawer().removeClass("is-open").attr("aria-hidden", "true");
        $scrim().removeClass("is-on").prop("hidden", true);
        if (trigger && typeof trigger.focus === "function") trigger.focus();
    }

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

    function gradeOrderValue(name) {
        var m = String(name || "").match(/(\d+)/);
        return m ? parseInt(m[1], 10) : 9999;
    }

    if (global.jQuery && global.jQuery.fn.dataTable) {
        global.jQuery.fn.dataTable.ext.type.order["grade-num-pre"] = gradeOrderValue;
    }

    function actionsHtml(kind, extra) {
        extra = extra || "";
        return '<div class="ks-row-actions">' +
            '<button type="button" class="btn btn-sm btn-outline-primary btn-edit-' + kind + '" aria-label="Editar" title="Editar"><i class="bi bi-pencil"></i><span class="ks-btn-label">Editar</span></button>' +
            '<div class="dropdown ks-row-menu">' +
            '<button type="button" class="btn btn-sm btn-outline-secondary dropdown-toggle" data-bs-toggle="dropdown" data-bs-display="static" aria-expanded="false" aria-label="Más acciones">Más</button>' +
            '<ul class="dropdown-menu dropdown-menu-end">' +
            extra +
            '<li><button type="button" class="dropdown-item btn-show-desc">Descripción</button></li>' +
            '<li><button type="button" class="dropdown-item text-danger btn-delete-' + kind + '">Eliminar</button></li>' +
            "</ul></div></div>";
    }

    function ident(grade, group, shift) {
        var g = (grade || "").trim();
        var n = (group || "").trim();
        var s = (shift || "").trim();
        var left = !g ? n : (!n ? g : (g + " " + n));
        if (!s) return left || "Grupo";
        return !left ? s : (left + " · " + s);
    }

    $(function () {
        $("#ksCatalogDrawerClose, #ksCatalogCancel, #ksCatalogDrawerScrim").on("click", close);
        $(document).on("keydown.ksCatalogDrawer", function (e) {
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

        $(document).on("click", ".btn-show-desc", function () {
            var row = $(this).closest("tr");
            var text = (row.attr("data-description") || "").trim();
            if (!text) text = (row.find("[class$='-description-text']").first().text() || "").trim();
            if (global.Swal) {
                global.Swal.fire({ title: "Descripción", text: text || "Sin descripción", confirmButtonText: "Cerrar" });
            }
        });
        var jump = document.getElementById("catalogSectionJump");
        if (jump) {
            jump.addEventListener("change", function () {
                var tab = document.querySelector('.ks-catalog-tabs [data-bs-target="' + jump.value + '"]');
                if (tab) tab.click();
            });
            document.querySelectorAll(".ks-catalog-tabs [role='tab']").forEach(function (tab) {
                tab.addEventListener("shown.bs.tab", function () {
                    jump.value = tab.getAttribute("data-bs-target");
                });
            });
        }

        var tabs = document.querySelectorAll(".ks-catalog-tabs [role='tab']");
        tabs.forEach(function (tab, i) {
            tab.addEventListener("keydown", function (e) {
                if (e.key !== "ArrowRight" && e.key !== "ArrowLeft" && e.key !== "Home" && e.key !== "End") return;
                e.preventDefault();
                var next = i;
                if (e.key === "ArrowRight") next = (i + 1) % tabs.length;
                if (e.key === "ArrowLeft") next = (i - 1 + tabs.length) % tabs.length;
                if (e.key === "Home") next = 0;
                if (e.key === "End") next = tabs.length - 1;
                tabs[next].focus();
                tabs[next].click();
            });
        });
    });

    global.KsCatalog = { open: open, close: close, dtLang: dtLang, actionsHtml: actionsHtml, ident: ident, gradeOrderValue: gradeOrderValue };
})(window);
