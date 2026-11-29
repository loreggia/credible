// Ctrl+K (or Cmd+K) and "/" focus the header's search box; ↑/↓ in the box move through its list instead of the caret.
const listeners = new Map<string, (event: KeyboardEvent) => void>();

function isTyping(target: EventTarget | null): boolean {
  if (!(target instanceof HTMLElement)) {
    return false;
  }

  return (
    target.isContentEditable ||
    ["INPUT", "TEXTAREA", "SELECT", "FLUENT-TEXT-INPUT", "FLUENT-TEXTAREA"].includes(target.tagName)
  );
}

export function register(id: string) {
  unregister(id);

  const listener = (event: KeyboardEvent) => {
    const input = document.getElementById(id);
    if (!input) {
      return;
    }

    const inBox = event.target instanceof Node && (event.target === input || input.contains(event.target));
    if ((event.key === "k" || event.key === "K") && (event.ctrlKey || event.metaKey)) {
      event.preventDefault();
      input.focus();
    } else if (event.key === "/" && !isTyping(event.target)) {
      event.preventDefault();
      input.focus();
    } else if (inBox && (event.key === "ArrowUp" || event.key === "ArrowDown")) {
      event.preventDefault();
    }
  };

  document.addEventListener("keydown", listener);
  listeners.set(id, listener);
}

export function unregister(id: string) {
  const listener = listeners.get(id);
  if (listener) {
    document.removeEventListener("keydown", listener);
    listeners.delete(id);
  }
}

export function focus(id: string) {
  document.getElementById(id)?.focus();
}
