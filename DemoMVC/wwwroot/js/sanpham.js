
const apiUrl = "/SanPham";

let products = [];
let productModal;

// Lấy token bảo mật
function getToken() {
    return document.querySelector(
        '#antiForgeryForm input[name="__RequestVerificationToken"]'
    ).value;
}

// Gửi Ajax request
async function request(url, method = "GET", data = null) {
    const headers = {};

    if (data !== null) {
        headers["Content-Type"] = "application/json";
    }

    if (method !== "GET") {
        headers["RequestVerificationToken"] = getToken();
    }

    const response = await fetch(url, {
        method: method,
        headers: headers,
        body: data !== null ? JSON.stringify(data) : null
    });

    let result = {};

    try {
        result = await response.json();
    } catch {
        result = {};
    }

    if (!response.ok) {
        throw new Error(
            result.message || "Có lỗi xảy ra khi xử lý dữ liệu"
        );
    }

    return result;
}

// READ: Lấy danh sách sản phẩm
async function loadProducts() {
    try {
        products = await request(`${apiUrl}/GetAll`);
        renderProducts(products);
    } catch (error) {
        alert(error.message);
    }
}

// Hiển thị danh sách
function renderProducts(data) {
    const table = document.getElementById("productTable");

    table.replaceChildren();

    if (data.length === 0) {
        const row = document.createElement("tr");
        const cell = document.createElement("td");

        cell.colSpan = 6;
        cell.className = "text-center";
        cell.textContent = "Không có dữ liệu";

        row.appendChild(cell);
        table.appendChild(row);
        return;
    }

    data.forEach(product => {
        const row = document.createElement("tr");

        const values = [
            product.id,
            product.tenSanPham,
            Number(product.gia).toLocaleString("vi-VN") + " đ",
            product.soLuong,
            product.moTa || ""
        ];

        values.forEach(value => {
            const cell = document.createElement("td");
            cell.textContent = value;
            row.appendChild(cell);
        });

        const actionCell = document.createElement("td");

        const editButton = document.createElement("button");
        editButton.className = "btn btn-warning btn-sm me-2";
        editButton.textContent = "Sửa";
        editButton.addEventListener("click", () => {
            editProduct(product.id);
        });

        const deleteButton = document.createElement("button");
        deleteButton.className = "btn btn-danger btn-sm";
        deleteButton.textContent = "Xóa";
        deleteButton.addEventListener("click", () => {
            deleteProduct(product.id);
        });

        actionCell.append(editButton, deleteButton);
        row.appendChild(actionCell);

        table.appendChild(row);
    });
}

// Mở modal thêm mới
function openCreateModal() {
    document.getElementById("modalTitle").textContent =
        "Thêm sản phẩm";

    document.getElementById("Id").value = "";
    document.getElementById("TenSanPham").value = "";
    document.getElementById("Gia").value = "";
    document.getElementById("SoLuong").value = "";
    document.getElementById("MoTa").value = "";
    document.getElementById("errorMessage").textContent = "";

    productModal.show();
}

// CREATE / UPDATE: Lưu sản phẩm
async function saveProduct() {
    const id = document.getElementById("Id").value;

    const product = {
        id: id ? Number(id) : 0,
        tenSanPham: document.getElementById("TenSanPham").value.trim(),
        gia: Number(document.getElementById("Gia").value),
        soLuong: Number(document.getElementById("SoLuong").value),
        moTa: document.getElementById("MoTa").value.trim()
    };

    const error = document.getElementById("errorMessage");

    error.textContent = "";

    if (!product.tenSanPham) {
        error.textContent = "Vui lòng nhập tên sản phẩm";
        return;
    }

    if (
        document.getElementById("Gia").value === "" ||
        !Number.isFinite(product.gia) ||
        product.gia < 0
    ) {
        error.textContent = "Giá sản phẩm không hợp lệ";
        return;
    }

    if (
        document.getElementById("SoLuong").value === "" ||
        !Number.isInteger(product.soLuong) ||
        product.soLuong < 0
    ) {
        error.textContent = "Số lượng không hợp lệ";
        return;
    }

    try {
        if (id) {
            // UPDATE
            await request(
                `${apiUrl}/Update?id=${id}`,
                "PUT",
                product
            );

            alert("Cập nhật sản phẩm thành công!");
        } else {
            // CREATE
            await request(
                `${apiUrl}/Create`,
                "POST",
                product
            );

            alert("Thêm sản phẩm thành công!");
        }

        productModal.hide();
        await loadProducts();

    } catch (err) {
        error.textContent = err.message;
    }
}

// Đưa dữ liệu lên form sửa
function editProduct(id) {
    const product = products.find(x => x.id === id);

    if (!product) {
        alert("Không tìm thấy sản phẩm");
        return;
    }

    document.getElementById("modalTitle").textContent =
        "Cập nhật sản phẩm";

    document.getElementById("Id").value = product.id;
    document.getElementById("TenSanPham").value =
        product.tenSanPham;

    document.getElementById("Gia").value = product.gia;
    document.getElementById("SoLuong").value =
        product.soLuong;

    document.getElementById("MoTa").value =
        product.moTa || "";

    document.getElementById("errorMessage").textContent = "";

    productModal.show();
}

// DELETE: Xóa sản phẩm
async function deleteProduct(id) {
    const confirmDelete = confirm(
        "Bạn có chắc chắn muốn xóa sản phẩm này?"
    );

    if (!confirmDelete) {
        return;
    }

    try {
        await request(
            `${apiUrl}/Delete?id=${id}`,
            "DELETE"
        );

        alert("Xóa sản phẩm thành công!");

        await loadProducts();

    } catch (error) {
        alert(error.message);
    }
}

// SEARCH: Tìm kiếm sản phẩm
document.getElementById("searchInput").addEventListener(
    "input",
    function () {
        const keyword = this.value.toLowerCase().trim();

        const filtered = products.filter(product =>
            product.tenSanPham.toLowerCase().includes(keyword) ||
            String(product.id).includes(keyword)
        );

        renderProducts(filtered);
    }
);

// Khởi chạy
document.addEventListener("DOMContentLoaded", function () {
    productModal = new bootstrap.Modal(
        document.getElementById("productModal")
    );

    loadProducts();
});
