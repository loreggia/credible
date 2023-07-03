import createQR from '../lib/qr/index.js';

window.addEventListener('load', () => {
    const source = document.getElementById('qrCodeData')
    const uri = source.getAttribute('data-url');
    const svg = createQR(uri, 'svg');
    const target = document.getElementById('qrCode');
    target.innerHTML = svg;
})
