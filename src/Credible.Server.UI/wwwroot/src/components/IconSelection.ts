export function scrollBy(containerId: string, amount: number) {
  const container = document.getElementById(containerId);
  container?.scrollBy(0, amount);
}
