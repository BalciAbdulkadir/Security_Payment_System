// site.js dosyasındaki IBAN kodunu bununla değiştir

document.addEventListener('DOMContentLoaded', function () {

    const ibanDisplayInput = document.getElementById('iban-display');

    if (ibanDisplayInput) {

        ibanDisplayInput.addEventListener('input', function (e) {

            const hiddenInput = document.getElementById('iban-value');

            // Sadece rakamlara izin ver
            let value = e.target.value.replace(/\D/g, '');

            // 24 rakamdan fazlasına izin verme
            if (value.length > 24) {
                value = value.substring(0, 24);
            }

            // Formatlama için parçaları bir dizeye ekleyelim
            const parts = [];

            if (value.length > 0) {
                parts.push(value.substring(0, 2));
            }
            if (value.length > 2) {
                parts.push(value.substring(2, 6));
            }
            if (value.length > 6) {
                parts.push(value.substring(6, 10));
            }
            if (value.length > 10) {
                parts.push(value.substring(10, 14));
            }
            if (value.length > 14) {
                parts.push(value.substring(14, 18));
            }
            if (value.length > 18) {
                parts.push(value.substring(18, 22));
            }
            if (value.length > 22) {
                parts.push(value.substring(22, 24));
            }

            // Parçaları aralarında birer boşlukla birleştir
            const formattedValue = parts.join(' ');

            // Görünen input'un değerini formatlanmış haliyle değiştir
            e.target.value = formattedValue;

            // Gizli olan 'iban-value' input'unun değerini 'TR' ön ekiyle ve temiz rakamlarla güncelle
            if (hiddenInput) {
                hiddenInput.value = 'TR' + value;
            }
        });
    }
});
document.addEventListener('DOMContentLoaded', function () {

    // --- KART NUMARASI FORMATLAMA ---
    const kartNoInput = document.getElementById('kart-no-input');
    if (kartNoInput) {
        kartNoInput.addEventListener('input', function (e) {
            // Sadece rakamlara izin ver
            let value = e.target.value.replace(/\D/g, '');
            // Her 4 karakterde bir boşluk ekle
            let formattedValue = value.replace(/(.{4})/g, '$1 ').trim();
            e.target.value = formattedValue;
        });
    }

});