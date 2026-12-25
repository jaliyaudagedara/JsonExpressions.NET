// A small CommonJS library: what it gives to expressions is what it puts in module.exports.
const itemsPerParcel = 2;
function count(items) {
    const quantity = items.reduce((sum, item) => sum + item.quantity, 0);

    return Math.ceil(quantity / itemsPerParcel);
}
function label(orderId, customerName) {
    return `${orderId} / ${customerName.toUpperCase()}`;
}

module.exports = { count, label };
