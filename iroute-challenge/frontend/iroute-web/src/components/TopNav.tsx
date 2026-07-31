"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { ThemeToggle } from "@/components/ThemeToggle";
import { DemoControl } from "@/components/DemoControl";

const items = [
  { href: "/", label: "Bandeja de archivos" },
  { href: "/historial", label: "Procesamientos" },
];

export function TopNav() {
  const pathname = usePathname();

  return (
    <header className="sticky top-0 z-30 border-b border-slate-800 bg-slate-950/95 backdrop-blur">
      <div className="mx-auto flex h-16 w-full max-w-[1440px] items-center justify-between gap-3 px-4 sm:px-6 lg:px-8">
        <div>
          <p className="text-[10px] font-semibold uppercase tracking-[0.2em] text-cyan-300/80">
            VORZUS
          </p>
          <h1 className="text-sm font-semibold text-white sm:text-base">
            iRoute Transaction Control
          </h1>
        </div>

        <div className="flex items-center gap-2">
          <DemoControl />
          <ThemeToggle />
          <nav aria-label="Navegación principal" className="flex items-center gap-1 rounded-lg border border-slate-800 bg-slate-900/70 p-1">
            {items.map((item) => {
              const active = pathname === item.href;

              return (
                <Link
                  key={item.href}
                  href={item.href}
                  aria-current={active ? "page" : undefined}
                  className={`rounded-md px-3 py-2 text-xs font-medium transition sm:px-4 sm:text-sm ${
                    active
                      ? "bg-cyan-400 text-slate-950"
                      : "text-slate-300 hover:bg-slate-800 hover:text-white"
                  }`}
                >
                  {item.label}
                </Link>
              );
            })}
          </nav>
        </div>
      </div>
    </header>
  );
}
