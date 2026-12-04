// Lesson page: jumping to a section (a plain "#id" link would leave the page because of <base href>) and
// highlighting the section being read in the index.
let observer;

export function scrollToSection(id) {
  document.getElementById(id)?.scrollIntoView({ behavior: "smooth", block: "start" });
}

export function watchSections(dotnet, ids) {
  unwatch();
  const visible = new Map();
  observer = new IntersectionObserver((entries) => {
    for (const e of entries) visible.set(e.target.id, e.isIntersecting);
    const current = ids.find((id) => visible.get(id));
    if (current) dotnet.invokeMethodAsync("OnSectionVisible", current);
  }, { rootMargin: "-80px 0px -60% 0px" });
  for (const id of ids) {
    const el = document.getElementById(id);
    if (el) observer.observe(el);
  }
}

export function unwatch() {
  observer?.disconnect();
  observer = undefined;
}
