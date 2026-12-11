export function focusOnReplacement(
  container: HTMLElement | undefined,
  destination: HTMLElement | undefined,
  originalFocus: Element | null | undefined,
): void {
  if (!container || !destination) {
    return;
  }

  const document = container.ownerDocument;
  const active = document.activeElement;
  if (container.contains(active) || (active === document.body && container.contains(originalFocus ?? null))) {
    destination.focus();
  }
}
