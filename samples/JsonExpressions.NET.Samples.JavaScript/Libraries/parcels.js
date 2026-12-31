const itemsPerParcel = 2;

function count(quantity) {
    return Math.ceil(quantity / itemsPerParcel);
}

function createLabel(orderId, customerName) {
    return `${orderId} / ${customerName.toUpperCase()}`;
}

module.exports = { count, createLabel };
