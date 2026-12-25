'use strict';
// Opt-in, single-visit observation. No names, coordinates, tokens, storage or requests.
function observeVisit(start, now = () => performance.now()) {
  const origin = now(), initial = {x:start.x, z:start.z};
  const first = {}, milestones = [], seen = new Set();
  let help = 0, rejected = 0, falls = 0, deaths = 0, rendered = 0;
  let hiddenAt = null, hiddenMs = 0;
  const seconds = ms => Math.round(ms / 10) / 100;
  const elapsed = () => seconds(now() - origin);
  function mark(key) {
    if (!Object.hasOwn(first, key)) first[key] = elapsed();
  }
  function visibility(hidden) {
    if (hidden && hiddenAt === null) hiddenAt = now();
    if (!hidden && hiddenAt !== null) {
      hiddenMs += now() - hiddenAt;
      hiddenAt = null;
    }
  }
  function sample(p, move, action, accepted) {
    if (move.x || move.z) mark('input');
    if (Math.hypot(p.x - initial.x, p.z - initial.z) >= .1) mark('moved');
    if (action) {
      mark('attempt');
      if (!accepted) { rejected++; mark('rejected'); }
    }
    for (const key of Object.keys(p.earned)) {
      if (seen.has(key)) continue;
      seen.add(key);
      milestones.push({key, seconds:elapsed(), xpTotal:p.xp});
    }
    if (p.metrics.falls > falls) { falls = p.metrics.falls; mark('fall'); }
    if ((p.metrics.deaths || 0) > deaths) { deaths = p.metrics.deaths; mark('death'); }
  }
  return {
    sample, visibility,
    openHelp() { help++; mark('help'); },
    render() { if (hiddenAt === null) rendered++; },
    finish(p, simTime) {
      const end = now();
      const hidden = hiddenMs + (hiddenAt === null ? 0 : end - hiddenAt);
      const visible = end - origin - hidden;
      return {
        schema:'raveldis.laren.visit.v1', mode:'local-test',
        seconds:seconds(end-origin), hiddenSeconds:seconds(hidden),
        simulationSeconds:Math.round(simTime*100)/100,
        renderedFps:visible >= 1000 ? Math.round(rendered * 10000 / visible) / 10 : null,
        first:{...first}, help, rejected, falls, deaths, xp:p.xp,
        manaSpent:p.metrics.manaSpent, milestones:milestones.slice()
      };
    }
  };
}
if (typeof module !== 'undefined') module.exports = observeVisit;
