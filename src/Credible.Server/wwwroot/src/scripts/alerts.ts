// Dismissible status messages: the close button removes its alert.
document.addEventListener("click", (e) => {
  const button = (e.target as Element | null)?.closest(".alert .btn-close");
  button?.closest(".alert")?.remove();
});
