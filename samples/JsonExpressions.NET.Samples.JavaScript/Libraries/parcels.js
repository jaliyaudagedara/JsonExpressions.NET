const itemsPerParcel = 2;

function count(quantity) {
    return Math.ceil(quantity / itemsPerParcel);
}

function label(orderId, customerName) {
    return `${orderId} / ${customerName.toUpperCase()}`;
}

module.exports = { count, label };
