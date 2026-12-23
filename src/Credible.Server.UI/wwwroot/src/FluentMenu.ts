/** The parts of Fluent UI's `fluent-menu` element used here. */
interface FluentMenuElement extends HTMLElement {
  _menuList?: HTMLElement;
  _trigger?: HTMLElement;
  setComponent(): void;
  slottedMenuListChanged(previous: HTMLElement[], current: HTMLElement[]): void;
  slottedTriggersChanged(previous: HTMLElement[], current: HTMLElement[]): void;
}

/**
 * Keeps a menu working when its element is moved, as Blazor does with a list's rows when they change places: the element
 * removes its trigger's and items' listeners when it's disconnected, but doesn't add them again when it's reconnected,
 * so its button no longer opens it. FluentMenuTest checks this with Fluent UI's real script, and tells when it's no longer
 * needed.
 */
async function reconnectMovedMenus() {
  const { prototype } = (await customElements.whenDefined("fluent-menu")) as unknown as {
    prototype: FluentMenuElement;
  };
  // called each time the element is connected; the trigger and the list aren't known yet the first time
  const setComponent = prototype.setComponent;
  prototype.setComponent = function () {
    setComponent.call(this);
    if (this._trigger && this._menuList) {
      this.slottedMenuListChanged([], [this._menuList]);
      this.slottedTriggersChanged([], [this._trigger]);
    }
  };
}

void reconnectMovedMenus();
