(() => {
    const root = document.querySelector("[data-ajax-crud]");
    if (!root) return;

    const config = JSON.parse(
        root.querySelector("#ajaxCrudConfig").textContent
    );
    const editorElement = document.getElementById("ajaxCrudEditorModal");
    const detailsElement = document.getElementById("ajaxCrudDetailsModal");
    const deleteElement = document.getElementById("ajaxCrudDeleteModal");
    const editorModal = bootstrap.Modal.getOrCreateInstance(editorElement);
    const detailsModal = bootstrap.Modal.getOrCreateInstance(detailsElement);
    const deleteModal = bootstrap.Modal.getOrCreateInstance(deleteElement);
    const editorForm = document.getElementById("ajaxCrudEditorForm");
    const editorFields = document.getElementById("ajaxCrudEditorFields");
    const editorError = document.getElementById("ajaxCrudEditorError");
    const saveButton = document.getElementById("ajaxCrudSaveButton");
    const deleteButton = document.getElementById("ajaxCrudDeleteButton");
    const deleteError = document.getElementById("ajaxCrudDeleteError");
    const token = document.querySelector(
        '#ajaxCrudToken input[name="__RequestVerificationToken"]'
    ).value;
    let activeId = null;
    let submitting = false;

    async function request(url, method = "GET", body = undefined) {
        const headers = { Accept: "application/json" };
        if (body !== undefined) headers["Content-Type"] = "application/json";
        if (method !== "GET") {
            headers["RequestVerificationToken"] = token;
        }

        const response = await fetch(url, {
            method,
            headers,
            body: body === undefined ? undefined : JSON.stringify(body)
        });

        let data = null;
        try {
            data = await response.json();
        } catch {
            data = null;
        }

        if (!response.ok) {
            const error = new Error(
                data?.detail || data?.message || "Không thể hoàn tất thao tác."
            );
            error.validationErrors = data?.errors || {};
            throw error;
        }

        return data;
    }

    function showMessage(message, type = "success") {
        const element = document.getElementById("ajaxCrudMessage");
        element.className = `alert alert-${type} mt-3`;
        element.textContent = message;
        window.clearTimeout(element.dismissTimer);
        element.dismissTimer = window.setTimeout(() => {
            element.classList.add("d-none");
        }, 5000);
    }

    function endpointWithId(url, id) {
        const endpoint = new URL(url, window.location.origin);
        endpoint.searchParams.set("id", id);
        return endpoint.toString();
    }

    function camelCase(name) {
        return name.length ? name[0].toLowerCase() + name.slice(1) : name;
    }

    function clearValidation() {
        editorError.textContent = "";
        editorError.classList.add("d-none");
        editorForm.querySelectorAll("[data-validation-for]").forEach((element) => {
            element.textContent = "";
        });
        editorForm.querySelectorAll(".is-invalid").forEach((element) => {
            element.classList.remove("is-invalid");
        });
    }

    function showValidation(error) {
        clearValidation();
        let hasFieldErrors = false;
        Object.entries(error.validationErrors || {}).forEach(([name, messages]) => {
            const field = Array.from(editorForm.elements).find(
                element => element.name?.toLowerCase() === name.toLowerCase()
            );
            const message = Array.isArray(messages) ? messages.join(" ") : String(messages);
            const validation = Array.from(
                editorForm.querySelectorAll("[data-validation-for]")
            ).find(element =>
                element.dataset.validationFor.toLowerCase() === name.toLowerCase()
            );

            if (field && validation) {
                field.classList.add("is-invalid");
                validation.textContent = message;
                hasFieldErrors = true;
            }
        });

        if (!hasFieldErrors) {
            editorError.textContent = error.message;
            editorError.classList.remove("d-none");
        } else if (error.message && Object.keys(error.validationErrors || {}).length === 0) {
            editorError.textContent = error.message;
            editorError.classList.remove("d-none");
        }
    }

    function formatValue(value, format) {
        if (value === null || value === undefined || value === "") return "";
        if (format === "date") return String(value).slice(0, 10);
        if (format === "currency") {
            return `${Number(value).toLocaleString("vi-VN")} đ`;
        }
        return String(value);
    }

    function createActionButton(label, action, id, style) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = `btn btn-sm ${style} me-1`;
        button.textContent = label;
        button.dataset.crudAction = action;
        button.dataset.id = id;
        return button;
    }

    function createRow(item) {
        const row = document.createElement("tr");
        const id = String(item[config.keyField]);
        row.dataset.recordId = id;

        config.columns.forEach(column => {
            const cell = document.createElement("td");
            cell.textContent = formatValue(item[column.field], column.format);
            row.appendChild(cell);
        });

        const actions = document.createElement("td");
        actions.append(
            createActionButton("Xem", "details", id, "btn-outline-info"),
            createActionButton("Sửa", "edit", id, "btn-outline-primary"),
            createActionButton("Xóa", "delete", id, "btn-outline-danger")
        );
        row.appendChild(actions);
        return row;
    }

    function pageUrl(page) {
        const url = new URL(window.location.href);
        const searchTerm = document.getElementById("searchString")?.value.trim() || "";
        const pageSize = document.getElementById("pageSize")?.value || config.pageSize;

        if (searchTerm) url.searchParams.set("searchString", searchTerm);
        else url.searchParams.delete("searchString");
        url.searchParams.set("pageSize", pageSize);
        url.searchParams.set("page", page);
        return url.toString();
    }

    function renderPager(paged) {
        const pager = document.querySelector("[data-ajax-crud-pager]");
        if (!pager) return;
        pager.replaceChildren();

        const info = document.createElement("span");
        info.className = "text-muted";
        info.dataset.crudPageInfo = "";
        info.textContent = `Trang ${paged.currentPage} / ${paged.totalPages}`;

        const nav = document.createElement("nav");
        nav.setAttribute("aria-label", "Điều hướng phân trang");
        const list = document.createElement("ul");
        list.className = "pagination mb-0";

        const addPage = (label, page, disabled, active = false) => {
            const item = document.createElement("li");
            item.className = `page-item${disabled ? " disabled" : ""}${active ? " active" : ""}`;
            if (disabled || active) {
                const span = document.createElement("span");
                span.className = "page-link";
                span.textContent = label;
                if (active) span.setAttribute("aria-current", "page");
                item.appendChild(span);
            } else {
                const link = document.createElement("a");
                link.className = "page-link";
                link.href = pageUrl(page);
                link.textContent = label;
                item.appendChild(link);
            }
            list.appendChild(item);
        };

        addPage("Trang trước", paged.currentPage - 1, paged.currentPage <= 1);
        const firstPage = Math.max(1, paged.currentPage - 2);
        const lastPage = Math.min(paged.totalPages, firstPage + 4);
        for (let page = firstPage; page <= lastPage; page++) {
            addPage(String(page), page, false, page === paged.currentPage);
        }
        addPage("Trang sau", paged.currentPage + 1, paged.currentPage >= paged.totalPages);

        nav.appendChild(list);
        pager.append(info, nav);
    }

    function matchesSearch(item) {
        const keyword = (document.getElementById("searchString")?.value || "")
            .trim()
            .split(/\s+/)
            .filter(Boolean)
            .join(" ");
        if (!keyword) return true;
        return config.searchFields.some(field =>
            String(item[field] ?? "").includes(keyword)
        );
    }

    async function refreshList(createdItem = null) {
        const url = new URL(config.listUrl, window.location.origin);
        const searchTerm = document.getElementById("searchString")?.value.trim() || "";
        const pageSize = document.getElementById("pageSize")?.value || config.pageSize;
        url.searchParams.set("searchString", searchTerm);
        url.searchParams.set("pageSize", pageSize);
        url.searchParams.set("page", config.currentPage);

        const paged = await request(url.toString());
        let items = paged.items;

        if (createdItem && matchesSearch(createdItem) &&
            !items.some(item => String(item[config.keyField]) ===
                String(createdItem[config.keyField]))) {
            items = [
                createdItem,
                ...items.filter(item => String(item[config.keyField]) !==
                    String(createdItem[config.keyField]))
            ];
            if (items.length > paged.pageSize) items = items.slice(0, paged.pageSize);
        }

        const rows = root.querySelector("[data-crud-rows]");
        rows.replaceChildren(...items.map(createRow));
        const emptyMessage = document.querySelector("[data-crud-empty]");
        if (emptyMessage) emptyMessage.classList.toggle("d-none", items.length > 0);
        config.currentPage = paged.currentPage;

        const total = document.querySelector("[data-crud-total]");
        if (total) total.textContent = `Tìm thấy ${paged.totalItems} bản ghi.`;
        renderPager(paged);
    }

    function setEditorMode(mode, item = null) {
        clearValidation();
        activeId = item ? item[config.keyField] : null;
        editorFields.replaceChildren(
            root.querySelector("#ajaxCrudFieldTemplate").content.cloneNode(true)
        );

        editorForm.querySelectorAll("[name]").forEach(field => {
            const createOnly = field.dataset.createOnly === "true";
            const editOnly = field.dataset.editOnly === "true";
            const hidden = (mode === "edit" && createOnly) ||
                (mode === "create" && editOnly);
            field.closest("[data-field-container]").classList.toggle("d-none", hidden);
            field.disabled = hidden;
            field.readOnly = mode === "edit" && field.dataset.key === "true";
            if (item && !createOnly) {
                const value = item[camelCase(field.name)] ?? "";
                field.value = field.type === "date" && value
                    ? String(value).slice(0, 10)
                    : value;
            }
        });

        document.getElementById("ajaxCrudEditorTitle").textContent =
            mode === "create" ? `Thêm ${config.entityLabel}` : `Sửa ${config.entityLabel}`;
        saveButton.textContent = mode === "create" ? "Lưu" : "Cập nhật";
        editorForm.dataset.mode = mode;
        editorModal.show();
    }

    async function openEditor(mode, id = null) {
        if (mode === "create") {
            setEditorMode(mode);
            return;
        }

        try {
            const item = await request(endpointWithId(config.detailsUrl, id));
            setEditorMode(mode, item);
        } catch (error) {
            showMessage(error.message, "danger");
        }
    }

    function renderDetails(item) {
        document.getElementById("ajaxCrudDetailsTitle").textContent =
            `Chi tiết ${config.entityLabel}`;
        const container = document.getElementById("ajaxCrudDetailsFields");
        container.replaceChildren();
        config.details.forEach(field => {
            const label = document.createElement("dt");
            label.className = "col-sm-4";
            label.textContent = field.label;
            const value = document.createElement("dd");
            value.className = "col-sm-8";
            value.textContent = formatValue(item[field.field], field.format);
            container.append(label, value);
        });
        detailsModal.show();
    }

    async function openDetails(id) {
        try {
            renderDetails(await request(endpointWithId(config.detailsUrl, id)));
        } catch (error) {
            showMessage(error.message, "danger");
        }
    }

    async function openDelete(id) {
        deleteError.textContent = "";
        deleteError.classList.add("d-none");
        try {
            const item = await request(endpointWithId(config.detailsUrl, id));
            activeId = id;
            document.getElementById("ajaxCrudDeleteLabel").textContent =
                item[config.deleteLabelField] || id;
            deleteModal.show();
        } catch (error) {
            showMessage(error.message, "danger");
        }
    }

    root.addEventListener("click", event => {
        const button = event.target.closest("[data-crud-action]");
        if (!button) return;
        const { crudAction, id } = button.dataset;
        if (crudAction === "details") void openDetails(id);
        if (crudAction === "edit") void openEditor("edit", id);
        if (crudAction === "delete") void openDelete(id);
    });

    document.querySelector("[data-crud-create]").addEventListener("click", () => {
        void openEditor("create");
    });

    editorForm.addEventListener("input", event => {
        if (event.target.name) {
            event.target.classList.remove("is-invalid");
            const validation = editorForm.querySelector(
                `[data-validation-for="${event.target.name}"]`
            );
            if (validation) validation.textContent = "";
        }
    });

    editorForm.addEventListener("submit", async event => {
        event.preventDefault();
        if (submitting) return;
        clearValidation();

        if (!editorForm.reportValidity()) return;

        const mode = editorForm.dataset.mode;
        const payload = {};
        new FormData(editorForm).forEach((value, name) => {
            const field = editorForm.elements.namedItem(name);
            if (field.dataset.valueType === "number") {
                payload[name] = value === "" ? null : Number(value);
            } else {
                payload[name] = value === "" && field.type === "date" ? null : value;
            }
        });

        submitting = true;
        saveButton.disabled = true;
        saveButton.innerHTML = '<span class="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>Đang lưu...';
        try {
            const url = mode === "create"
                ? config.createUrl
                : endpointWithId(config.updateUrl, activeId);
            const savedItem = await request(url, "POST", payload);
            editorModal.hide();
            showMessage(mode === "create" ? "Đã thêm dữ liệu." : "Đã cập nhật dữ liệu.");
            try {
                await refreshList(mode === "create" ? savedItem : null);
            } catch {
                showMessage("Đã lưu dữ liệu nhưng không thể làm mới danh sách.", "warning");
            }
        } catch (error) {
            showValidation(error);
        } finally {
            submitting = false;
            saveButton.disabled = false;
            saveButton.textContent =
                editorForm.dataset.mode === "create" ? "Lưu" : "Cập nhật";
        }
    });

    deleteButton.addEventListener("click", async () => {
        if (submitting || activeId === null) return;
        submitting = true;
        deleteButton.disabled = true;
        deleteButton.innerHTML = '<span class="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>Đang xóa...';
        try {
            await request(
                endpointWithId(config.deleteUrl, activeId),
                "POST",
                {}
            );
            deleteModal.hide();
            showMessage("Đã xóa dữ liệu.");
            try {
                await refreshList();
            } catch {
                showMessage("Đã xóa dữ liệu nhưng không thể làm mới danh sách.", "warning");
            }
        } catch (error) {
            deleteError.textContent = error.message;
            deleteError.classList.remove("d-none");
        } finally {
            submitting = false;
            deleteButton.disabled = false;
            deleteButton.textContent = "Xóa";
        }
    });
})();
