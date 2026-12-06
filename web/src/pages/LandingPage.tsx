import type { MouseEvent } from 'react'
import { Link, useLocation } from 'react-router-dom'

interface Step {
  title: string
  body: string
  label: string
  image?: string
  alt?: string
  trace?: boolean
}

const steps: Step[] = [
  {
    title: 'Confirm the receiving site',
    body: 'Pick the hospital, lab, or blood bank that will receive the sample. Pulse keeps the site details ready for the next dispatch.',
    label: 'Receiving site',
    image: '/images/receiving-site.jpg',
    alt: 'Hospital reception area prepared to receive a sample',
  },
  {
    title: 'Send with a clear priority',
    body: 'Choose routine, urgent, or stat. The fee and deadline are shown before the order is created.',
    label: 'Sample box',
    image: '/images/sample-box.jpg',
    alt: 'Sealed insulated sample box on a clean desk',
  },
  {
    title: 'Watch every handover',
    body: 'Follow the rider, read the temperature trail, and approve or reject the delivered sample with a clear record.',
    label: 'Live trace',
    trace: true,
  },
]

const audiences = [
  {
    name: 'Hospitals',
    body: 'Move blood, lab samples, and urgent specimens between sites without chasing calls.',
    detail: 'Dispatch from one place',
  },
  {
    name: 'Laboratories',
    body: 'Keep collection and receiving teams aligned with a shared, time-stamped trail.',
    detail: 'Cleaner handovers',
  },
  {
    name: 'Blood banks',
    body: 'Give time-critical samples a visible route, priority, and delivery decision.',
    detail: 'Clear chain of custody',
  },
]

const features = [
  'One record from pickup to receiving decision',
  'Live rider position on the map',
  'Temperature readings in the order trail',
  'Accept or reject with a written reason',
]

function PulseMark({ light = false }: { light?: boolean }) {
  const location = useLocation()

  const handleClick = (event: MouseEvent<HTMLAnchorElement>) => {
    if (location.pathname !== '/') {
      return
    }

    if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) {
      return
    }

    event.preventDefault()
    window.scrollTo({ top: 0, behavior: 'smooth' })
  }

  return (
    <Link to="/" onClick={handleClick} className="inline-flex items-center gap-3" aria-label="Pulse home">
      <svg className="size-9" viewBox="0 0 40 40" fill="none" aria-hidden="true">
        <rect width="40" height="40" rx="12" fill={light ? '#fffcf7' : '#17150f'} />
        <path
          d="M6 22h6l3.5-9 5 17 4.5-12 3 4H34"
          stroke={light ? '#17150f' : '#e4572e'}
          strokeWidth="3"
          strokeLinecap="round"
          strokeLinejoin="round"
        />
      </svg>
      <span className={`font-display text-2xl font-semibold tracking-tight ${light ? 'text-paper' : 'text-ink'}`}>
        Pulse
      </span>
    </Link>
  )
}

function ImageBox({
  label,
  image,
  alt,
  className = '',
  eager = false,
  hideCaption = false,
}: {
  label: string
  image?: string
  alt?: string
  className?: string
  eager?: boolean
  hideCaption?: boolean
}) {
  return (
    <div className={`image-box ${className}`}>
      {image ? (
        <>
          <img
            className="image-box__media"
            src={image}
            alt={alt ?? label}
            loading={eager ? 'eager' : 'lazy'}
            decoding="async"
          />
          <div className="image-box__scrim" />
          {hideCaption ? null : (
            <div className="image-box__caption">
              <p className="image-box__label text-paper">{label}</p>
            </div>
          )}
        </>
      ) : (
        <>
          <div className="image-box__icon">
            <svg className="size-6" viewBox="0 0 24 24" fill="none" aria-hidden="true">
              <rect x="3" y="5" width="18" height="14" rx="3" stroke="currentColor" strokeWidth="1.8" />
              <circle cx="9" cy="10" r="1.8" fill="currentColor" />
              <path d="m4 17 5-4 4 3 3-2 4 3" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" />
            </svg>
          </div>
          <p className="image-box__label">{label}</p>
        </>
      )}
    </div>
  )
}

export function LandingPage() {
  return (
    <div className="min-h-screen bg-cream">
      <header className="sticky top-0 z-40 border-b border-hairline bg-cream/90 backdrop-blur-xl">
        <div className="page-shell flex max-w-7xl items-center justify-between gap-4 py-4">
          <PulseMark />
          <nav className="hidden items-center gap-8 text-sm font-semibold text-muted md:flex" aria-label="Public navigation">
            <a className="transition-colors hover:text-ink" href="#how">How it works</a>
            <a className="transition-colors hover:text-ink" href="#pricing">Pricing</a>
            <a className="transition-colors hover:text-ink" href="#trust">Trust</a>
          </nav>
          <div className="flex items-center gap-2 sm:gap-3">
            <Link className="hidden px-3 text-sm font-bold text-ink hover:text-ember sm:inline" to="/signin">
              Sign in
            </Link>
            <Link className="button-primary !px-4 !py-2.5 sm:!px-5" to="/signup">
              Create account
            </Link>
          </div>
        </div>
      </header>

      <main>
        <section className="relative overflow-hidden border-b border-hairline">
          <div
            className="pointer-events-none absolute inset-0"
            style={{
              background:
                'radial-gradient(circle at 78% 12%, rgba(228,87,46,0.14), transparent 34%), radial-gradient(circle at 8% 92%, rgba(46,74,59,0.12), transparent 32%)',
            }}
          />
          <div className="page-shell relative grid max-w-7xl gap-12 py-14 lg:grid-cols-[1.05fr_0.95fr] lg:items-center lg:py-24">
            <div>
              <p className="eyebrow flex items-center gap-2">
                <span className="size-2 rounded-full bg-ember" />
                Lagos medical dispatch
              </p>
              <h1 className="display-title mt-6 text-6xl leading-[0.88] sm:text-7xl lg:text-[5.4rem]">
                Samples in <span className="text-ember">motion.</span>
                <br />
                Decisions in confidence.
              </h1>
              <p className="mt-7 max-w-xl text-base leading-relaxed text-muted sm:text-lg">
                Pulse connects hospitals with nearby riders for urgent blood and lab deliveries. Every pickup, temperature reading, and handover stays in one clear record.
              </p>
              <div className="mt-9 flex flex-wrap gap-3">
                <Link className="button-primary" to="/signup">
                  Start a hospital account
                </Link>
                <Link className="button-secondary" to="/signin">
                  Sign in to dispatch
                </Link>
              </div>
              <div className="mt-12 grid max-w-lg grid-cols-3 gap-4 border-t border-hairline pt-6">
                <div>
                  <p className="font-display text-xl font-semibold">24/7</p>
                  <p className="mt-1 text-xs text-muted">Dispatch ready</p>
                </div>
                <div>
                  <p className="font-display text-xl font-semibold">Live</p>
                  <p className="mt-1 text-xs text-muted">Rider position</p>
                </div>
                <div>
                  <p className="font-display text-xl font-semibold">Logged</p>
                  <p className="mt-1 text-xs text-muted">Every handover</p>
                </div>
              </div>
            </div>

            <div className="relative">
              <div className="float-slow">
                <ImageBox
                  className="h-[380px] lg:h-[520px]"
                  label="Handover moment"
                  image="/images/handover-moment.jpg"
                  alt="Gloved hands passing a sealed sample box during a handover"
                  eager
                />
              </div>
              <div className="float-card absolute bottom-5 left-4 w-[min(19rem,80%)] sm:bottom-7 sm:left-6">
                <div className="flex items-center justify-between gap-3">
                  <p className="text-[10px] font-bold tracking-[0.18em] text-muted uppercase">Live order</p>
                  <span className="rounded-full bg-forest/12 px-2.5 py-1 text-[10px] font-bold text-forest">In transit</span>
                </div>
                <p className="mt-3 font-display text-2xl font-semibold">St. Mary’s Lab</p>
                <div className="mt-4 grid grid-cols-2 gap-3">
                  <div className="rounded-2xl bg-cream p-3">
                    <p className="text-[10px] text-muted">Temperature</p>
                    <p className="mt-1 font-semibold">4.6 °C</p>
                  </div>
                  <div className="rounded-2xl bg-cream p-3">
                    <p className="text-[10px] text-muted">Priority</p>
                    <p className="mt-1 font-semibold uppercase">Stat</p>
                  </div>
                </div>
                <p className="mt-4 text-xs text-muted">Rider is nine minutes from the receiving site.</p>
              </div>
            </div>
          </div>
        </section>

        <section className="border-b border-hairline bg-paper">
          <div className="page-shell max-w-7xl grid gap-6 py-8 sm:grid-cols-2 lg:grid-cols-4">
            <div className="flex items-start gap-3">
              <span className="mt-1 size-2 rounded-full bg-ember" />
              <p className="text-sm font-semibold">Hospital-owned sites</p>
            </div>
            <div className="flex items-start gap-3">
              <span className="mt-1 size-2 rounded-full bg-forest" />
              <p className="text-sm font-semibold">Rider handover proof</p>
            </div>
            <div className="flex items-start gap-3">
              <span className="mt-1 size-2 rounded-full bg-amber" />
              <p className="text-sm font-semibold">Temperature trail</p>
            </div>
            <div className="flex items-start gap-3">
              <span className="mt-1 size-2 rounded-full bg-clay" />
              <p className="text-sm font-semibold">Accept or reject control</p>
            </div>
          </div>
        </section>

        <section id="how" className="border-b border-hairline bg-cream">
          <div className="page-shell max-w-7xl grid gap-12 py-16 lg:grid-cols-[0.8fr_1.2fr] lg:py-24">
            <div className="lg:sticky lg:top-28 lg:self-start">
              <p className="eyebrow">How it works</p>
              <h2 className="section-title mt-4">Built for the handover.</h2>
              <p className="mt-5 max-w-md text-sm leading-relaxed text-muted">
                Fewer calls, fewer guesses, and a clear record of what happened on every delivery.
              </p>
              <Link className="button-secondary mt-7" to="/signup">
                Set up a site
              </Link>
            </div>
            <div className="space-y-6">
              {steps.map((step, index) => (
                <article key={step.title} className="surface grid gap-6 p-5 sm:grid-cols-[0.9fr_1.1fr] sm:p-6">
                  {step.trace ? (
                    <div className="image-box h-44 sm:h-full">
                      <svg className="pointer-events-none absolute inset-0 size-full p-5" viewBox="0 0 220 200" fill="none" aria-hidden="true">
                        <path className="route-dash" d="M25 150C70 145 75 70 115 95S165 150 195 45" stroke="#e4572e" strokeWidth="3" strokeLinecap="round" />
                        <circle cx="25" cy="150" r="6" fill="#2e4a3b" />
                        <circle cx="195" cy="45" r="6" fill="#e4572e" />
                      </svg>
                      <div className="absolute inset-x-0 bottom-0 space-y-2 p-4">
                        <div className="flex items-center justify-between rounded-xl bg-paper/90 px-3 py-2 text-xs">
                          <span>Pickup logged</span>
                          <span className="font-bold">08:12</span>
                        </div>
                        <div className="flex items-center justify-between rounded-xl bg-paper/90 px-3 py-2 text-xs">
                          <span>Temperature OK</span>
                          <span className="font-bold">08:41</span>
                        </div>
                        <div className="flex items-center justify-between rounded-xl bg-paper/90 px-3 py-2 text-xs">
                          <span>Delivered</span>
                          <span className="font-bold">09:03</span>
                        </div>
                      </div>
                    </div>
                  ) : (
                    <ImageBox className="h-44 sm:h-full" label={step.label} image={step.image} alt={step.alt} />
                  )}
                  <div className="flex flex-col justify-center">
                    <p className="text-xs font-bold text-ember">0{index + 1}</p>
                    <h3 className="mt-3 text-2xl font-semibold">{step.title}</h3>
                    <p className="mt-3 text-sm leading-relaxed text-muted">{step.body}</p>
                  </div>
                </article>
              ))}
            </div>
          </div>
        </section>

        <section className="border-b border-hairline bg-paper">
          <div className="page-shell max-w-7xl py-16 lg:py-24">
            <div className="flex flex-wrap items-end justify-between gap-6">
              <div>
                <p className="eyebrow">Who it is for</p>
                <h2 className="section-title mt-4">One route, many teams.</h2>
              </div>
              <p className="max-w-md text-sm leading-relaxed text-muted">
                Built around the people who collect, move, receive, and approve time-critical samples.
              </p>
            </div>
            <div className="mt-10 grid gap-5 md:grid-cols-3">
              {audiences.map((item, index) => (
                <article
                  key={item.name}
                  className={`rounded-3xl border p-7 transition-transform duration-200 hover:-translate-y-1 ${
                    index === 1 ? 'border-ember bg-ember text-paper' : 'border-hairline bg-cream text-ink'
                  }`}
                >
                  <p className={`text-xs font-bold tracking-[0.16em] uppercase ${index === 1 ? 'text-paper/75' : 'text-ember-deep'}`}>
                    0{index + 1}
                  </p>
                  <h3 className="mt-8 text-3xl font-semibold">{item.name}</h3>
                  <p className={`mt-3 text-sm leading-relaxed ${index === 1 ? 'text-paper/85' : 'text-muted'}`}>
                    {item.body}
                  </p>
                  <p className={`mt-8 border-t pt-5 text-sm font-bold ${index === 1 ? 'border-paper/25' : 'border-hairline'}`}>
                    {item.detail}
                  </p>
                </article>
              ))}
            </div>
          </div>
        </section>

        <section id="pricing" className="border-b border-hairline bg-sand">
          <div className="page-shell max-w-7xl grid gap-10 py-16 lg:grid-cols-[0.9fr_1.1fr] lg:items-center lg:py-24">
            <div>
              <p className="eyebrow">Pricing</p>
              <h2 className="section-title mt-4">Clear before dispatch.</h2>
              <p className="mt-5 max-w-lg text-sm leading-relaxed text-muted">
                Pulse shows the fee before an order is created. No vague calls, no surprise after the rider arrives.
              </p>
              <div className="mt-7 flex flex-wrap gap-2">
                <span className="chip">Base fee</span>
                <span className="chip">Distance</span>
                <span className="chip">Priority</span>
              </div>
            </div>
            <div className="surface p-6 sm:p-8">
              <div className="flex items-center justify-between gap-4 border-b border-hairline pb-6">
                <div>
                  <p className="text-[11px] font-bold tracking-[0.18em] text-muted uppercase">Order estimate</p>
                  <p className="mt-2 font-display text-3xl font-semibold">Shown before you create the order</p>
                </div>
                <span className="rounded-full bg-forest/12 px-3 py-1.5 text-xs font-bold text-forest">Clear pricing</span>
              </div>
              <div className="mt-6 space-y-4">
                <div className="flex items-center justify-between gap-4">
                  <p className="text-sm">Base dispatch</p>
                  <p className="text-sm font-semibold">Calculated</p>
                </div>
                <div className="flex items-center justify-between gap-4">
                  <p className="text-sm">Distance between sites</p>
                  <p className="text-sm font-semibold">Calculated</p>
                </div>
                <div className="flex items-center justify-between gap-4">
                  <p className="text-sm">Routine, urgent, or stat</p>
                  <p className="text-sm font-semibold">Shown upfront</p>
                </div>
              </div>
              <div className="mt-7 rounded-2xl bg-ink p-5 text-paper">
                <p className="text-sm font-semibold">You approve before the rider moves.</p>
                <p className="mt-1 text-xs text-paper/70">The order record keeps the fee, route, priority, and decision together.</p>
              </div>
            </div>
          </div>
        </section>

        <section id="trust" className="border-b border-hairline bg-paper">
          <div className="page-shell max-w-7xl grid gap-12 py-16 lg:grid-cols-[1fr_1fr] lg:items-center lg:py-24">
            <div>
              <p className="eyebrow">Trust by design</p>
              <h2 className="section-title mt-4">Every step leaves a trace.</h2>
              <p className="mt-5 max-w-lg text-sm leading-relaxed text-muted">
                Pulse is built for the moment a sample changes hands. The record should tell you what happened, when, and who approved it.
              </p>
              <ul className="mt-8 space-y-4">
                {features.map((feature) => (
                  <li key={feature} className="flex items-start gap-3 text-sm">
                    <span className="mt-1.5 size-2 shrink-0 rounded-full bg-ember" />
                    <span>{feature}</span>
                  </li>
                ))}
              </ul>
            </div>
            <ImageBox
              className="h-[380px] lg:h-[480px]"
              label="Lagos hospital handover"
              image="/images/lagos-handover.jpg"
              alt="Hospital staff completing a sample handover in Lagos"
              hideCaption
            />
          </div>
        </section>

        <section className="relative overflow-hidden bg-ink text-paper">
          <svg className="pointer-events-none absolute inset-0 size-full opacity-70" viewBox="0 0 1200 380" fill="none" aria-hidden="true">
            <path className="route-dash" d="M-20 330C160 310 220 120 400 150S650 340 820 220 1030 80 1220 130" stroke="#e4572e" strokeWidth="2" strokeLinecap="round" />
            <circle cx="400" cy="150" r="6" fill="#e9a23b" />
            <circle cx="820" cy="220" r="6" fill="#fffcf7" />
          </svg>
          <div className="page-shell relative max-w-7xl py-20 text-center lg:py-28">
            <p className="text-[11px] font-bold tracking-[0.22em] text-paper/60 uppercase">Ready when you are</p>
            <h2 className="display-title mx-auto mt-5 max-w-3xl text-5xl sm:text-6xl lg:text-7xl">
              Move the next sample with confidence.
            </h2>
            <p className="mx-auto mt-6 max-w-xl text-sm leading-relaxed text-paper/70">
              Set up your hospital site, add your receiving locations, and dispatch in minutes.
            </p>
            <div className="mt-9 flex flex-wrap justify-center gap-3">
              <Link className="button-light" to="/signup">
                Create hospital account
              </Link>
              <Link className="button-ghost" to="/signin">
                Sign in
              </Link>
            </div>
          </div>
        </section>
      </main>

      <footer className="border-t border-paper/10 bg-ink text-paper">
        <div className="page-shell max-w-7xl grid gap-10 py-12 sm:grid-cols-2 lg:grid-cols-4">
          <div>
            <PulseMark light />
            <p className="mt-4 max-w-xs text-xs leading-relaxed text-paper/60">
              Medical dispatch for hospitals, labs, and blood banks in Lagos.
            </p>
          </div>
          <div>
            <p className="text-xs font-bold tracking-[0.16em] text-paper/50 uppercase">Product</p>
            <div className="mt-4 space-y-2 text-sm text-paper/75">
              <a className="block hover:text-paper" href="#how">How it works</a>
              <a className="block hover:text-paper" href="#pricing">Pricing</a>
              <a className="block hover:text-paper" href="#trust">Trust</a>
            </div>
          </div>
          <div>
            <p className="text-xs font-bold tracking-[0.16em] text-paper/50 uppercase">Account</p>
            <div className="mt-4 space-y-2 text-sm text-paper/75">
              <Link className="block hover:text-paper" to="/signin">Sign in</Link>
              <Link className="block hover:text-paper" to="/signup">Create account</Link>
            </div>
          </div>
          <div>
            <p className="text-xs font-bold tracking-[0.16em] text-paper/50 uppercase">Contact</p>
            <p className="mt-4 text-sm leading-relaxed text-paper/75">
              Support is handled by your Pulse coordinator.
            </p>
            <p className="mt-2 text-xs text-paper/50">Lagos, Nigeria</p>
          </div>
        </div>
        <div className="border-t border-paper/10">
          <div className="page-shell max-w-7xl py-6 text-xs text-paper/50">
            © {new Date().getFullYear()} Pulse. Built for critical handovers.
          </div>
        </div>
      </footer>
    </div>
  )
}
