// A hidden tab gets no animation frames and its timers are slowed down to one a minute. Workers are not, so this one keeps
// the beat for the page: a host who looks at another tab must not stop the match for everybody else.
let beat = 0;
onmessage = ({ data: pause }) => {
  clearInterval(beat);
  if (pause) beat = setInterval(() => postMessage(0), pause);
};
