import type { ReactNode } from "react";

/** 20 birimlik çizgi simgeler. Hepsi elde çizildi, dışarıdan bir şey yüklenmez. */
const shapes = {
  check: <path d="M4 10.5l4 4 8-9" />,
  warning: <><path d="M10 3L18 17H2z" /><path d="M10 8v4M10 14.4v.1" /></>,
  alert: <><circle cx="10" cy="10" r="7.5" /><path d="M10 6v4.5M10 13.4v.1" /></>,
  clock: <><circle cx="10" cy="10" r="7.5" /><path d="M10 6v4l2.8 2" /></>,
  dash: <path d="M5 10h10" />,
  lock: <><rect x="4" y="9" width="12" height="8" rx="2" /><path d="M7 9V6.5a3 3 0 016 0V9" /></>,
  right: <path d="M8 5l5 5-5 5" />,
  left: <path d="M12 5l-5 5 5 5" />,
  mail: <><rect x="2.5" y="4.5" width="15" height="11" rx="2" /><path d="M3 6l7 5 7-5" /></>,
  chat: <path d="M3 17l1.2-3.6A6.8 6.8 0 1110 16.8a7 7 0 01-3.3-.8z" />,
  calendar: <><rect x="3" y="4.5" width="14" height="12.5" rx="2" /><path d="M3 8.5h14M7 2.8v3M13 2.8v3" /></>,
  document: <><path d="M5 2.5h6.5L15.5 6.5V17.5H5z" /><path d="M11 2.8V7h4M7.5 10.5h5M7.5 13.5h5" /></>,
  pay: <><rect x="2.5" y="5" width="15" height="10.5" rx="2" /><circle cx="10" cy="10.25" r="2.2" /></>,
  camera: <><path d="M2.5 6.5h3.2L7 4.5h6l1.3 2h3.2v9.5h-15z" /><circle cx="10" cy="10.8" r="2.8" /></>,
  undo: <><path d="M7 4L3.5 7.5 7 11" /><path d="M4 7.5h8a4.5 4.5 0 010 9H9" /></>,
  home: <><path d="M3 9.5L10 3.5l7 6" /><path d="M5 8.5v8h10v-8" /></>,
  team: <><circle cx="7.5" cy="7" r="3" /><path d="M2 16.5c.6-3.4 2.7-4.8 5.5-4.8s4.9 1.4 5.5 4.8" /><path d="M13 4.3a3 3 0 010 5.4M15 12.3c1.7.7 2.7 2.1 3 4.2" /></>,
  inbox: <><path d="M3 11.5l2.5-7h9l2.5 7v5H3z" /><path d="M3 11.5h4l1 2h4l1-2h4" /></>,
  missing: <><path d="M5 2.5h6.5L15.5 6.5V17.5H5z" strokeDasharray="2.6 2.6" /><path d="M10.2 8.5v4M10.2 14.9v.1" /></>,
  hourglass: <path d="M5 3h10M5 17h10M6 3c0 4 3 5 4 7-1 2-4 3-4 7M14 3c0 4-3 5-4 7 1 2 4 3 4 7" />,
  eye: <><path d="M2 10c2-3.7 4.7-5.5 8-5.5s6 1.8 8 5.5c-2 3.7-4.7 5.5-8 5.5S4 13.7 2 10z" /><circle cx="10" cy="10" r="2.4" /></>,
  sun: <><circle cx="10" cy="10" r="3.6" /><path d="M10 2.3v1.7M10 16v1.7M2.3 10H4M16 10h1.7M4.6 4.6l1.2 1.2M14.2 14.2l1.2 1.2M4.6 15.4l1.2-1.2M14.2 5.8l1.2-1.2" /></>,
  week: <><rect x="3" y="4" width="14" height="12" rx="2" /><path d="M7.7 4v12M12.3 4v12" /></>,
  grid: <path d="M3 4h14v12H3zM3 8h14M3 12h14M8 4v12" />,
  moon: <path d="M16.5 11.8A7 7 0 118.2 3.5a5.6 5.6 0 008.3 8.3z" />,
  files: <><path d="M7 2.8h5.5L16 6.3v8H7z" /><path d="M4 6v11.2h9" /></>,
  tune: <><path d="M3 6h8M15 6h2M3 14h2M9 14h8" /><circle cx="13" cy="6" r="2" /><circle cx="7" cy="14" r="2" /></>,
  company: <path d="M4 17V3.5h8V17M12 8h4.5v9M2.5 17h15M6.7 7h2.6M6.7 10.3h2.6" />,
  bell: <><path d="M5 14V9a5 5 0 0110 0v5l1.2 1H3.8z" /><path d="M8.5 17.3h3" /></>,
  logout: <path d="M8 3.5H4v13h4M12 6.5l3.5 3.5-3.5 3.5M15 10H7.5" />,
  plus: <path d="M10 4v12M4 10h12" />,
  upload: <path d="M10 13.5V4M6 7.5L10 3.5l4 4M3.5 13v3.5h13V13" />,
  download: <path d="M10 3.5V13M6 9.5l4 4 4-4M3.5 16.5h13" />,
  edit: <path d="M4 16l.8-3.5L13.5 3.8l2.7 2.7-8.7 8.7z" />,
  dots: <path d="M4.5 10h.1M10 10h.1M15.5 10h.1" strokeWidth="3" />,
  gavel: <path d="M8 4l6 6M6.2 5.8l6 6M12.8 2.8l3.5 3.5M10 9l-6.5 6.5M11 17h6" />,
  key: <><circle cx="6.5" cy="13.5" r="3.5" /><path d="M9 11l7-7M13 7l2.2 2.2" /></>,
  shield: <path d="M10 2.8l6 2.2v4.6c0 3.7-2.3 6.2-6 7.6-3.7-1.4-6-3.9-6-7.6V5z" />,
  idCard: <><rect x="2.5" y="4.5" width="15" height="11" rx="2" /><circle cx="7" cy="9" r="1.7" /><path d="M4.7 13c.4-1.3 1.2-1.9 2.3-1.9s1.9.6 2.3 1.9M12 8.5h3M12 11.5h3" /></>,
  heart: <path d="M10 16.5C5 13 3 10.7 3 7.9a3.6 3.6 0 017-1.2 3.6 3.6 0 017 1.2c0 2.8-2 5.1-7 8.6z" />,
  helmet: <path d="M3 13.5a7 7 0 0114 0M2 13.5h16v2H2zM8 6.8V4.5h4v2.3" />,
  signature: <path d="M3 15.5h14M4 12c2-6 4.5-8 5.2-6.8S6.5 12 7.8 12s2-2.5 3-2.5.4 2.2 1.7 2.2S14 11 16 11" />,
  retry: <><path d="M16 10a6 6 0 11-1.8-4.3" /><path d="M16.5 2.8v3.7h-3.7" /></>,
  archive: <path d="M3 4h14v3.5H3zM4.5 7.5V16.5h11V7.5M8 11h4" />,
  personIn: <><circle cx="8" cy="6.8" r="3" /><path d="M2.5 16.5c.6-3.4 2.6-4.9 5.5-4.9s4.9 1.5 5.5 4.9M15.5 5v5M13 7.5h5" /></>,
  personOut: <><circle cx="8" cy="6.8" r="3" /><path d="M2.5 16.5c.6-3.4 2.6-4.9 5.5-4.9s4.9 1.5 5.5 4.9M13 7.5h5" /></>,
  star: <path d="M10 3l2.1 4.5 4.9.6-3.6 3.4.9 4.9L10 14l-4.3 2.4.9-4.9L3 8.1l4.9-.6z" />,
  phone: <path d="M6 3l2 4-1.8 1.6a10 10 0 005.2 5.2L13 12l4 2v2.5c-7 1.5-15-6-13.5-13.5z" />,
  cash: <path d="M6 17c6 0 9-2.5 9-6.5M8.5 3v14M5 9l7-3M5 12.5l7-3" />,
  person: <><circle cx="10" cy="6.8" r="3.2" /><path d="M3.8 17c.7-4 3-5.7 6.2-5.7s5.5 1.7 6.2 5.7" /></>,
  enter: <path d="M12 3.5h4v13h-4M8 6.5l3.5 3.5L8 13.5M11 10H3.5" />,
  help: <><circle cx="10" cy="10" r="7.5" /><path d="M7.8 8a2.2 2.2 0 114 1.2c-.7.9-1.8 1.1-1.8 2.4M10 14.3v.1" /></>,
} satisfies Record<string, ReactNode>;

export type IconName = keyof typeof shapes;

/** Süs değil yazının yanındaki işarettir; ekran okuyucu yazıyı okur, simgeyi atlar. */
export const Icon = ({ name, size = 20 }: { name: IconName; size?: number }) => (
  <svg viewBox="0 0 20 20" width={size} height={size} fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    {shapes[name]}
  </svg>
);
