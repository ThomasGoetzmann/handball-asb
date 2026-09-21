// PROTOTYPE issue #194 (jetable) — à supprimer avec Prototypes/Issue194Calendrier une fois une
// variante retenue. Écoute Gauche/Droite au niveau document pour piloter PrototypeSwitcher.razor,
// sans intercepter la saisie dans un champ/textarea/contenteditable.
let handler = null;

export function registerArrowKeys(dotNetRef) {
  handler = (event) => {
    const target = event.target;
    if (target && (target.tagName === "INPUT" || target.tagName === "TEXTAREA" || target.isContentEditable)) {
      return;
    }

    if (event.key === "ArrowLeft") {
      dotNetRef.invokeMethodAsync("Previous");
    } else if (event.key === "ArrowRight") {
      dotNetRef.invokeMethodAsync("Next");
    }
  };
  document.addEventListener("keydown", handler);
}

export function unregisterArrowKeys() {
  if (handler) {
    document.removeEventListener("keydown", handler);
    handler = null;
  }
}
