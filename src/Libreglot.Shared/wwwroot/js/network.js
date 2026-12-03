// Connection state for NetworkNotice.razor: whether the device is online, and a call when that changes.
const watchers = new Map();
let next = 0;

export function watch(dotnet) {
  const id = ++next;
  const changed = () => dotnet.invokeMethodAsync("Changed", navigator.onLine);
  window.addEventListener("online", changed);
  window.addEventListener("offline", changed);
  watchers.set(id, changed);
  return { id, online: navigator.onLine };
}

export function unwatch(id) {
  const changed = watchers.get(id);
  if (!changed) return;
  window.removeEventListener("online", changed);
  window.removeEventListener("offline", changed);
  watchers.delete(id);
}
