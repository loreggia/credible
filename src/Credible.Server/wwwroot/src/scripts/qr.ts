import createQR from "@paulmillr/qr";

window.addEventListener("load", () => {
  const source = document.getElementById("qrCodeData");
  const target = document.getElementById("qrCode");
  if (!source || !target) {
    return;
  }
  const uri = source.getAttribute("data-url");
  if (!uri) {
    return;
  }
  const svg = createQR(uri, "svg");
  target.innerHTML = svg;
});
