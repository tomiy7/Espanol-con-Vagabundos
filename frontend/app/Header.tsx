"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import { useAuth } from "../src/hooks/useAuth";
import { ChevronDownIcon, CloseIcon, MenuIcon } from "../src/components/icons";

const navLinkClass =
    "rounded-md px-1 py-1 text-zinc-800 underline-offset-[6px] decoration-2 decoration-zinc-900/40 transition hover:text-zinc-950 hover:underline aria-[current=page]:underline aria-[current=page]:decoration-zinc-900";

const menuItemClass =
    "block w-full px-4 py-2.5 text-left text-sm text-zinc-700 transition hover:bg-sun focus-visible:bg-sun";

const mobileLinkClass =
    "block rounded-xl px-3 py-3 text-base font-medium text-zinc-800 transition hover:bg-white/70 aria-[current=page]:bg-white/70";

export default function Header() {
    const router = useRouter();
    const pathname = usePathname();

    const {
        user,
        isAuthenticated,
        loading,
        logout
    } = useAuth();

    const [isMenuOpen, setIsMenuOpen] = useState(false);
    const [isMobileOpen, setIsMobileOpen] = useState(false);
    const menuRef = useRef<HTMLDivElement>(null);
    const headerRef = useRef<HTMLElement>(null);

    // Meniji se zatvaraju na Escape i na klik van njih.
    useEffect(() => {
        if (!isMenuOpen && !isMobileOpen) return;

        function handlePointer(event: PointerEvent) {
            const target = event.target as Node;

            if (!menuRef.current?.contains(target)) {
                setIsMenuOpen(false);
            }

            if (!headerRef.current?.contains(target)) {
                setIsMobileOpen(false);
            }
        }

        function handleKey(event: KeyboardEvent) {
            if (event.key === "Escape") {
                setIsMenuOpen(false);
                setIsMobileOpen(false);
            }
        }

        document.addEventListener("pointerdown", handlePointer);
        document.addEventListener("keydown", handleKey);

        return () => {
            document.removeEventListener("pointerdown", handlePointer);
            document.removeEventListener("keydown", handleKey);
        };
    }, [isMenuOpen, isMobileOpen]);

    function closeMobile() {
        setIsMobileOpen(false);
    }

    function handleLogout() {
        logout();
        setIsMenuOpen(false);
        setIsMobileOpen(false);
        router.push("/");
    }

    function handleAboutClick(event: React.MouseEvent<HTMLAnchorElement>) {
        setIsMobileOpen(false);

        if (pathname === "/") {
            event.preventDefault();

            document.getElementById("o-nama")?.scrollIntoView({
                behavior: "smooth",
                block: "start",
            });
        }
    }

    function getVagabundoName() {
        const name =
            user?.firstName ||
            user?.username ||
            "Moj nalog";

        const gender = user?.gender?.trim().toLowerCase();

        if (
            gender === "female" ||
            gender === "žensko" ||
            gender === "zensko"
        ) {
            return `Vagabunda ${name}`;
        }

        if (
            gender === "male" ||
            gender === "muško" ||
            gender === "musko"
        ) {
            return `Vagabundo ${name}`;
        }

        return name;
    }

    function currentFor(href: string) {
        return pathname === href || pathname.startsWith(`${href}/`) ? "page" : undefined;
    }

    return (
        <header ref={headerRef} className="sticky top-0 z-40 w-full border-b border-zinc-900/10 bg-lavender">
            <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-4 py-2.5 sm:px-6">

                <Link
                    href="/"
                    className="font-brand text-[26px] leading-none tracking-wide text-ink transition hover:text-zinc-900 sm:text-[30px]"
                >
                    Español con Vagabundos
                </Link>

                <button
                    type="button"
                    onClick={() => setIsMobileOpen(!isMobileOpen)}
                    aria-expanded={isMobileOpen}
                    aria-controls="mobile-menu"
                    className="flex items-center gap-2 rounded-full bg-white/70 px-3 py-2 text-[15px] font-medium text-zinc-800 transition hover:bg-white sm:hidden"
                >
                    {isMobileOpen ? <CloseIcon className="h-5 w-5" /> : <MenuIcon className="h-5 w-5" />}
                    Meni
                </button>

                <nav aria-label="Glavna navigacija" className="hidden items-center gap-5 whitespace-nowrap text-[15px] font-medium sm:flex">

                    <Link
                        href="/#o-nama"
                        onClick={handleAboutClick}
                        className={navLinkClass}
                    >
                        O nama
                    </Link>

                    <Link href="/courses" aria-current={currentFor("/courses")} className={navLinkClass}>
                        Kursevi
                    </Link>

                    <Link
                        href="/enrollment"
                        aria-current={currentFor("/enrollment")}
                        className={navLinkClass}
                    >
                        Prijava na kurs
                    </Link>

                    {loading ? null : isAuthenticated ? (
                        <div ref={menuRef} className="relative">

                            <button
                                type="button"
                                onClick={() => setIsMenuOpen(!isMenuOpen)}
                                aria-expanded={isMenuOpen}
                                aria-controls="account-menu"
                                className="flex items-center gap-2 rounded-full bg-white/70 py-1.5 pl-3 pr-2.5 text-zinc-800 transition hover:bg-white"
                            >
                                <svg
                                    xmlns="http://www.w3.org/2000/svg"
                                    fill="currentColor"
                                    viewBox="0 0 24 24"
                                    aria-hidden="true"
                                    className="h-5 w-5 shrink-0"
                                >
                                    <path d="M12 12a5 5 0 1 0 0-10 5 5 0 0 0 0 10Zm0 2c-5.33 0-8 2.67-8 6v2h16v-2c0-3.33-2.67-6-8-6Z" />
                                </svg>

                                <span className="truncate">{getVagabundoName()}</span>

                                <ChevronDownIcon className={`h-4 w-4 shrink-0 transition-transform ${isMenuOpen ? "rotate-180" : ""}`} />
                            </button>

                            {isMenuOpen && (
                                <div
                                    id="account-menu"
                                    className="absolute right-0 top-full z-50 mt-2 w-56 overflow-hidden rounded-2xl border border-zinc-900/10 bg-white py-1 shadow-lg shadow-zinc-900/10"
                                >

                                    <Link
                                        href="/my-account"
                                        onClick={() => setIsMenuOpen(false)}
                                        className={menuItemClass}
                                    >
                                        Moj nalog
                                    </Link>

                                    {user?.role === "admin" && (
                                        <Link
                                            href="/admin"
                                            onClick={() => setIsMenuOpen(false)}
                                            className={menuItemClass}
                                        >
                                            Admin panel
                                        </Link>
                                    )}

                                    {user?.role === "professor" && (
                                        <Link
                                            href="/professor"
                                            onClick={() => setIsMenuOpen(false)}
                                            className={menuItemClass}
                                        >
                                            Profesorski panel
                                        </Link>
                                    )}

                                    <div className="my-1 border-t border-zinc-100" />

                                    <button
                                        type="button"
                                        onClick={handleLogout}
                                        className={menuItemClass}
                                    >
                                        Odjavi se
                                    </button>

                                </div>
                            )}
                        </div>
                    ) : (
                        <>
                            <Link href="/login" aria-current={currentFor("/login")} className={navLinkClass}>
                                Prijava
                            </Link>

                            <Link
                                href="/register"
                                className="rounded-full bg-zinc-900 px-4 py-2 text-white transition hover:bg-zinc-700"
                            >
                                Registracija
                            </Link>
                        </>
                    )}
                </nav>
            </div>

            {isMobileOpen && (
                <nav
                    id="mobile-menu"
                    aria-label="Meni"
                    className="border-t border-zinc-900/10 px-4 pb-4 pt-2 sm:hidden"
                >
                    <Link href="/#o-nama" onClick={handleAboutClick} className={mobileLinkClass}>
                        O nama
                    </Link>
                    <Link href="/courses" onClick={closeMobile} aria-current={currentFor("/courses")} className={mobileLinkClass}>
                        Kursevi
                    </Link>
                    <Link href="/enrollment" onClick={closeMobile} aria-current={currentFor("/enrollment")} className={mobileLinkClass}>
                        Prijava na kurs
                    </Link>

                    <div className="my-2 border-t border-zinc-900/10" />

                    {loading ? null : isAuthenticated ? (
                        <>
                            <p className="px-3 pb-1 pt-2 text-sm text-zinc-600">{getVagabundoName()}</p>
                            <Link href="/my-account" onClick={closeMobile} aria-current={currentFor("/my-account")} className={mobileLinkClass}>
                                Moj nalog
                            </Link>
                            {user?.role === "admin" && (
                                <Link href="/admin" onClick={closeMobile} aria-current={currentFor("/admin")} className={mobileLinkClass}>
                                    Admin panel
                                </Link>
                            )}
                            {user?.role === "professor" && (
                                <Link href="/professor" onClick={closeMobile} aria-current={currentFor("/professor")} className={mobileLinkClass}>
                                    Profesorski panel
                                </Link>
                            )}
                            <button type="button" onClick={handleLogout} className={`${mobileLinkClass} w-full text-left`}>
                                Odjavi se
                            </button>
                        </>
                    ) : (
                        <div className="grid grid-cols-2 gap-3 pt-2">
                            <Link
                                href="/login"
                                onClick={closeMobile}
                                className="rounded-full border border-zinc-900/20 bg-white px-4 py-2.5 text-center font-medium text-zinc-900"
                            >
                                Prijava
                            </Link>
                            <Link
                                href="/register"
                                onClick={closeMobile}
                                className="rounded-full bg-zinc-900 px-4 py-2.5 text-center font-medium text-white"
                            >
                                Registracija
                            </Link>
                        </div>
                    )}
                </nav>
            )}
        </header>
    );
}
