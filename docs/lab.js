'use strict';

// The C# lab owns the diagnosis. This page draws the evidence and checks your guess.
(() => {
  const byId = id => document.getElementById(id);
  const make = (tag, text = '', css = '') => {
    const node = document.createElement(tag);
    node.textContent = text;
    if (css) node.className = css;
    return node;
  };
  const local = location.origin === 'http://127.0.0.1:8766';
  const reduced = matchMedia('(prefers-reduced-motion: reduce)');
  const predictions = [...byId('answers').querySelectorAll('button')];
  const seek = byId('seek'), play = byId('play'), rows = byId('rows');
  const windowMinutes = Math.max(...recordedCases.map(r => r.runtime));
  const percent = minutes => (100 * minutes / windowMinutes) + '%';
  const clock = minute => {
    const [h, m] = current.start.split(':').map(Number);
    const t = h * 60 + m + Math.floor(minute);
    return [Math.floor(t / 60) % 24, t % 60].map(n => String(n).padStart(2, '0')).join(':');
  };
  const clues = {
    shared: 'The query feeds the writer. Buffered rows can still be waiting on storage when the query blocks. In this model either stall stops the same stage.',
    parallel: 'All rows were staged before 05:00. The writer needs 38 minutes to write them. A separate SQL query needs 54 minutes to check the batch against the load totals. Both must finish before release.',
    unknown: 'The export ran 84 minutes. A separate trace confirms 54 minutes of required work plus 18 blocked, with no catch-up. We have both writer timestamps but no handoff.',
    gap: 'The export ran 84 minutes. The lock stopped required work for 18 minutes. The writer logged a stall at 05:26, then its recorder went quiet.',
    nested: 'Both workers pause the same delivery stage. One writer stall sits inside the lock. Two more touch at 05:30. The logger sent them out of order.'
  };
  let current, index, animation = 0, position = 0, request, events = [], revealed = false;
  const choices = recordedCases.map((report, i) => {
    const button = make('button', report.title);
    button.type = 'button';
    button.addEventListener('click', () => select(i));
    byId('choices').append(button);
    return button;
  });

  function band(rail, a, b, css) {
    const block = make('span', '', css);
    block.style.left = percent(a);
    block.style.width = percent(b - a);
    rail.append(block);
  }

  function lane(label, ranges, minutes, css, overlaps) {
    const line = make('div', '', 'lane');
    const rail = make('div', '', 'rail');
    const description = ranges.map(r => clock(r.start) + '–' +
      (r.end === null ? 'end unknown' : clock(r.end))).join(', ');
    rail.setAttribute('role', 'img');
    rail.setAttribute('aria-label', description);
    rail.title = description;
    for (const r of ranges) {
      if (r.end === null) {
        const pin = make('span', '?', 'open-end');
        pin.style.left = percent(r.start);
        rail.append(pin);
      } else band(rail, r.start, r.end, 'band ' + css);
    }
    for (const [a, b] of overlaps) band(rail, a, b, 'stripe');
    rail.append(make('span', '', 'needle'));
    line.append(make('span', label), rail, make('span', minutes === null ? 'End ?' : minutes + ' min', 'duration'));
    rows.append(line);
  }

  function drawClock() {
    const locks = current.intervals.filter(r => r.source === 'lock');
    const writes = current.intervals.filter(r => r.source === 'writer').sort((a,b) => a.start - b.start);
    const overlaps = [];
    for (const lock of locks) for (const w of writes) {
      if (w.end === null) continue;
      const a = Math.max(lock.start, w.start), b = Math.min(lock.end, w.end);
      if (a < b) overlaps.push([a, b]);
    }
    // One scale keeps the two traces aligned when a different branch wins.
    seek.max = windowMinutes;
    byId('axis').replaceChildren();
    for (let i = 0; i <= 6; i++) {
      const tick = make('span', clock(i * windowMinutes / 6));
      tick.style.left = percent(i * windowMinutes / 6);
      byId('axis').append(tick);
    }
    rows.replaceChildren();
    lane('Lock', locks, current.lockMinutes, '', overlaps);
    lane('Writer', writes, current.writerMinutes, 'writer', overlaps);
    lane('Covered', current.merged, current.covered, 'total', overlaps);
    const times = ranges => ranges.map(r => clock(r.start) + (r.end === null ? '–?' : '–' + clock(r.end))).join(', ');
    byId('legend').textContent = 'Lock ' + times(locks) + '  ·  Writer ' + times(writes) +
      (overlaps.length ? '  ·  Stripes mark ' + current.overlap + ' min counted twice.' : '  ·  Missing stop excluded.');
    events = [...new Set([0, ...current.intervals.flatMap(r => [r.start, r.end]), current.writerFinish, current.producerFinish, current.runtime, windowMinutes]
      .filter(n => n !== null))].sort((a,b) => a - b);
    move(27);
  }

  function move(minute) {
    position = Math.min(minute, windowMinutes);
    const t = Math.floor(position);
    rows.style.setProperty('--at', percent(position));
    seek.value = t;
    const time = clock(t);
    if (byId('readout').textContent !== time) byId('readout').textContent = time;
    const active = current.intervals.filter(r => r.start <= t && r.end !== null && t < r.end);
    const missing = current.intervals.some(r => r.end === null && t >= r.start);
    const staged = current.scenario === 'parallel';
    const note = revealed && t >= current.runtime ? 'Released at ' + current.finish
      : staged && t >= current.writerFinish && t < current.producerFinish ? 'File closed. Checking totals.'
      : staged && t >= current.producerFinish ? 'Totals verified.'
      : staged && active.length === 1 && active[0].source === 'lock' ? 'Totals blocked. Writer has staged rows.'
      : missing ? 'Writer stop unknown' : active.length > 1 ? 'Both stalled · count once'
      : active.length ? (active[0].source === 'lock' ? 'Lock wait' : 'Writer stalled') : 'No recorded stall';
    if (byId('active').textContent !== note) {
      byId('active').textContent = note;
      rows.classList.toggle('both', active.length > 1);
    }
    seek.setAttribute('aria-valuetext', time + ' · ' + note);
  }

  function pause(resume = false) {
    cancelAnimationFrame(animation);
    animation = 0;
    play.textContent = reduced.matches ? 'Next event →' : resume ? '▶ Resume' : '▶ Replay';
  }
  play.addEventListener('click', () => {
    if (animation) return pause(true);
    if (reduced.matches) {
      move(events.find(n => n > position) ?? 0);
      return;
    }
    const offset = play.textContent.includes('Resume') ? position : 0;
    const start = performance.now();
    play.textContent = 'Ⅱ Pause';
    function frame(now) {
      move(offset + Math.max(0, now - start) / 145);
      if (position >= windowMinutes) return pause();
      animation = requestAnimationFrame(frame);
    }
    animation = requestAnimationFrame(frame);
  });
  seek.addEventListener('input', () => {
    pause(+seek.value < windowMinutes);
    move(+seek.value);
  });
  reduced.addEventListener('change', () => pause());
  document.addEventListener('visibilitychange', () => { if (document.hidden && animation) pause(true); });

  function trace(agent) {
    const details = make('details'), summary = make('summary', agent.name);
    summary.append(make('span', agent.calls + ' / 6'));
    const steps = make('ol');
    for (const step of agent.trace) steps.append(make('li', step));
    details.append(summary, steps, make('p', 'Stop · ' + agent.stop));
    return details;
  }
  function reveal(choice) {
    const r = current;
    const guess = choice.dataset.guess;
    const answer = r.writerImpact === null ? '?' : String(r.writerImpact);
    for (const b of predictions) b.setAttribute('aria-pressed', b === choice);
    byId('status').textContent = (guess === answer ? 'You’ve got it. ' : 'Check the dependency. ') +
      (answer === '?' ? 'The writer’s impact is still unknown.' : 'The writer added ' + answer + ' minutes to delivery.');
    if (revealed) return;
    revealed = true;
    const stats = [
      ['File delivered', r.finish], ['Writer added', answer === '?' ? 'Unknown' : answer + ' min'],
      ['Delay explained', r.explained + ' min'], ['Still open', r.unexplained + ' min']
    ];
    byId('numbers').replaceChildren(...stats.map(([label, value]) => {
      const node = make('div', label, 'stat');
      node.append(make('span', value));
      return node;
    }));
    byId('decision').textContent = r.verdict;
    const jumps = byId('milestones');
    jumps.replaceChildren();
    jumps.hidden = r.scenario !== 'parallel';
    if (!jumps.hidden) {
      for (const [label, when] of [['File closed', r.writerFinish], ['Totals verified', r.producerFinish]]) {
        const jump = make('button', label + ' ' + clock(when));
        jump.type = 'button';
        jump.addEventListener('click', () => { pause(true); move(when); });
        jumps.append(jump);
      }
    }
    const arithmetic = r.writerMinutes === null ? 'Only the 18-minute lock has both endpoints.'
      : r.raw + ' min of observations − ' + r.overlap + ' min of overlap = ' + r.covered + ' min of coverage.';
    const rerun = r.writerImpact === null ? '' : ' Fixing only the writer saves ' + r.writerImpact + ' min.';
    const branches = r.writerFinish === null ? '' : ' The file waits ' +
      Math.max(0, r.producerFinish - r.writerFinish) + ' minutes after close. ' +
      'Without its stall the writer closes it at ' + clock(r.writerFinish - r.writerMinutes) + ', then waits ' +
      Math.max(0, r.producerFinish - r.writerFinish + r.writerMinutes) + ' minutes for the check.';
    byId('guide').textContent = arithmetic + branches + rerun;
    byId('follow').textContent = r.next;
    byId('agents').replaceChildren(...r.agents.map(trace));
    byId('result').hidden = false;
    for (const rail of rows.querySelectorAll('.rail')) {
      const flag = make('span', '', 'finish');
      flag.style.left = percent(r.runtime);
      flag.title = 'Delivered ' + r.finish;
      rail.append(flag);
    }
    move(position);
  }
  for (const button of predictions) button.addEventListener('click', () => reveal(button));

  async function select(i) {
    pause();
    request?.abort();
    const task = request = new AbortController();
    index = i;
    revealed = false;
    byId('result').hidden = true;
    choices.forEach((b,n) => b.setAttribute('aria-pressed', n === i));
    for (const b of predictions) {
      b.disabled = true;
      b.setAttribute('aria-pressed', 'false');
    }
    play.disabled = seek.disabled = true;
    const recorded = recordedCases[i];
    byId('intro').textContent = clues[recorded.scenario];
    byId('status').textContent = '';
    byId('mode').textContent = local ? 'Asking six agents…' : 'Recorded C# replay';
    current = recorded;
    if (local) {
      const timer = setTimeout(() => task.abort(), 5000);
      try {
        const response = await fetch('/api/run/' + encodeURIComponent(recorded.scenario), {
          signal: task.signal, cache: 'no-store', redirect: 'error'
        });
        if (!response.ok) throw new Error('No live report');
        const live = await response.json();
        if (task !== request) return;
        if (live.scenario !== recorded.scenario) throw new Error('Unexpected case');
        current = live;
        byId('mode').textContent = 'Live local C# run';
      } catch {
        if (task !== request) return;
        byId('mode').textContent = 'Local run unavailable · recorded C# replay';
      } finally {
        clearTimeout(timer);
      }
    }
    drawClock();
    play.disabled = seek.disabled = false;
    for (const b of predictions) b.disabled = false;
  }
  function restart(i) {
    select(i);
    choices[i].focus({preventScroll:true});
    byId('choices').scrollIntoView({block:'start'});
  }
  byId('next').addEventListener('click', () => restart((index + 1) % choices.length));
  byId('reset').addEventListener('click', () => restart(index));
  select(0);
})();
