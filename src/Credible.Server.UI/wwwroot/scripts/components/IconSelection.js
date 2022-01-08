export function scrollIntoView(containerId, iconName) {
    const container = document.getElementById(containerId);
    const icon = container.querySelector("." + iconName);
    if (icon) {
        icon.scrollIntoView();
    }
}