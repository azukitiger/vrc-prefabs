import anchors from "./anchors.json";

function redirect() {
  if (typeof window === "undefined") {
    return;
  }
  const base = "/vrc-prefabs/docs/";
  const path = window.location.pathname;
  const id = decodeURIComponent(window.location.hash.slice(1));
  if ((path === base || path === base.slice(0, -1)) && id && anchors[id]) {
    window.location.replace(base.slice(0, -1) + anchors[id]);
  }
}

export function onRouteDidUpdate() {
  redirect();
}
