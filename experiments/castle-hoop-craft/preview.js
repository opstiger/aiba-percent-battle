(() => {
  'use strict';

  const views = {
    side: {position: [5.7, 2.75, -9.8], target: [0, 1.8, -10.1], fov: 44},
    detail: {position: [2.25, 1.10, -9.9], target: [.13, 1.27, -11.0], fov: 42},
  };
  let fovView, currentView = 'side', showCrafted = true;

  function syncFittings() {
    const original = environmentRoot.getObjectByName('forgedHoopFittings');
    const replacement = environmentRoot.getObjectByName('castleForgedFittings');
    if (!original || !replacement) return;
    original.visible = !showCrafted;
    replacement.visible = showCrafted;
  }

  async function start() {
    for (let n = 0; !window.BOOT_READY; n += 1) {
      if (n === 300) throw new Error('Timed out starting the aiBA game');
      await new Promise(resolve => setTimeout(resolve, 100));
    }
    applyScenePreset('walkingCastle', {persist: false});
    hidePanel();
    const director = window.updateCameraDirector;
    window.updateCameraDirector = function (dt) {
      const owner = director.call(this, dt);
      const view = currentScenePreset === 'walkingCastle' ? views[currentView] : undefined;
      if (view !== fovView) {
        fovView = view;
        if (view) window.AIBACameraFov.request('castle-hoop-craft', view.fov, 100);
        else window.AIBACameraFov.release('castle-hoop-craft');
        AIBAWalkingCastle.setTimeOfDay(view ? .45 : null);
      }
      if (view) {
        rig.pos.set(...view.position);
        rig.look.set(...view.target);
        return 'craft-preview';
      }
      return owner;
    };
    const ready = await environmentRoot.userData.placeState?.hoopFittingsReady;
    syncFittings();
    const timer = setInterval(syncFittings, 240);
    window.addEventListener('pagehide', () => clearInterval(timer), {once: true});
    return !!ready;
  }

  window.castleHoopCraft = {
    ready: start(),
    version(name) { showCrafted = name === 'crafted'; syncFittings(); },
    view(name) { currentView = name; },
    practice() {
      if (G.practice && (G.state === 'round' || G.state === 'cinematic')) return;
      if (currentScenePreset !== 'walkingCastle') applyScenePreset('walkingCastle', {persist: false});
      goDiff('contest', true);
      pickDiff('easy');
      setCameraMode(1, {silent: true});
      startPractice();
      syncFittings();
    },
  };
})();
