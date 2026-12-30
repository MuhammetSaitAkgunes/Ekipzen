export function Logo() {
  return (
    <span role="img" aria-label="Ekipzen" className="ez-logo">
      <svg viewBox="0 0 32 32" width="34" height="34" aria-hidden="true">
        <rect className="ez-logo__bg" width="32" height="32" rx="10" />
        <path className="ez-logo__bars" d="M10 9.5h12M10 16h8M10 22.5h12" strokeWidth="3" strokeLinecap="round" fill="none" />
        <circle className="ez-logo__dot" cx="23" cy="16" r="2.4" />
      </svg>
      <span className="ez-logo__word" aria-hidden="true">Ekipzen</span>
    </span>
  );
}
