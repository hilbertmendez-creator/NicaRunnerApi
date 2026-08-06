
interface PositionBadgeProps {
  position: number
}

/** Medalla SVG: cinta + disco con número para podio (1-3). */
function MedalSvg({
  ribbonColor,
  discColor,
  discStroke,
  label,
  position,
}: {
  ribbonColor: string
  discColor: string
  discStroke: string
  label: string
  position: number
}) {
  return (
    <span
      title={label}
      aria-label={label}
      style={{ display: 'inline-flex', flexDirection: 'column', alignItems: 'center' }}
    >
      <svg
        width="26"
        height="30"
        viewBox="0 0 26 30"
        fill="none"
        xmlns="http://www.w3.org/2000/svg"
        aria-hidden="true"
      >
        {/* Cinta izquierda */}
        <path d="M9 2 L4 10 L9 10 Z" fill={ribbonColor} opacity="0.85" />
        {/* Cinta derecha */}
        <path d="M17 2 L22 10 L17 10 Z" fill={ribbonColor} opacity="0.85" />
        {/* Disco de medalla */}
        <circle cx="13" cy="19" r="9" fill={discColor} />
        <circle cx="13" cy="19" r="9" stroke={discStroke} strokeWidth="1" />
        {/* Número */}
        <text
          x="13"
          y="23"
          textAnchor="middle"
          fontSize="9"
          fontWeight="700"
          fontFamily="Inter, system-ui, sans-serif"
          fill="#fff"
        >
          {position}
        </text>
      </svg>
    </span>
  )
}

export function PositionBadge({ position }: PositionBadgeProps) {
  if (position === 1) {
    return (
      <MedalSvg
        ribbonColor="#CA8A04"
        discColor="#EAB308"
        discStroke="#A16207"
        label="1er Lugar — Oro"
        position={1}
      />
    )
  }
  if (position === 2) {
    return (
      <MedalSvg
        ribbonColor="#64748B"
        discColor="#94A3B8"
        discStroke="#475569"
        label="2do Lugar — Plata"
        position={2}
      />
    )
  }
  if (position === 3) {
    return (
      <MedalSvg
        ribbonColor="#92400E"
        discColor="#B45309"
        discStroke="#78350F"
        label="3er Lugar — Bronce"
        position={3}
      />
    )
  }

  return (
    <div
      style={{
        display: 'inline-flex',
        alignItems: 'center',
        justifyContent: 'center',
        minWidth: 26,
        height: 26,
        padding: '0 6px',
        borderRadius: 13,
        background: 'var(--bg-th, #f4f4f5)',
        border: '1px solid var(--bd, #e4e4e7)',
        color: 'var(--tx-hi, #18181b)',
        fontSize: 12,
        fontWeight: 500,
        fontFamily: 'Inter, system-ui',
      }}
    >
      {position}
    </div>
  )
}
