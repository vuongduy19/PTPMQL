
const apiUrl = "/SanPham";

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
        window.location.reload();

    } catch (err) {
        error.textContent = err.message;
    }
}

// Đưa dữ liệu trên dòng đang hiển thị lên form sửa
function editProduct(button) {
    document.getElementById("modalTitle").textContent =
        "Cập nhật sản phẩm";

    document.getElementById("Id").value = button.dataset.id;
    document.getElementById("TenSanPham").value =
        button.dataset.name;

    document.getElementById("Gia").value = button.dataset.price;
    document.getElementById("SoLuong").value =
        button.dataset.quantity;

    document.getElementById("MoTa").value =
        button.dataset.description || "";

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
        window.location.reload();

    } catch (error) {
        alert(error.message);
    }
}

// Khởi chạy
document.addEventListener("DOMContentLoaded", function () {
    productModal = new bootstrap.Modal(
        document.getElementById("productModal")
    );
});
