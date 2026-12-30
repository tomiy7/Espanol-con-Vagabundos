import type { Metadata } from "next";
import { Poppins } from "next/font/google";
import localFont from "next/font/local";
import "./globals.css";
import Header from "./Header";
import Footer from "./Footer";
import { SITE_URL, TITLE_TEMPLATE } from "../src/lib/siteUrl";

// Poppins je font koji globals.css vec trazi (--font-poppins)
const poppins = Poppins({
    variable: "--font-poppins",
    subsets: ["latin", "latin-ext"],
    weight: ["400", "500", "600", "700"],
});

// Natpis sa logoa (samo latinica + spanska slova, bez č/ć/đ)
const chaddlewood = localFont({
    variable: "--font-chaddlewood",
    src: "./fonts/chaddlewood.woff",
    display: "swap",
});

export const metadata: Metadata = {
    metadataBase: new URL(SITE_URL),
    title: {
        // Pocetna (i sve strane bez svog naslova)
        default: "Español con Vagabundos",
        // Ostale strane: "Prijava | Español con Vagabundos"
        template: TITLE_TEMPLATE,
    },
    description: "Online kursevi španskog jezika za početnike, uživo preko Zoom-a: grupno, u paru ili individualno.",
    // Slika za pregled linka je app/opengraph-image.jpg (Next je sam dodaje).
    openGraph: {
        type: "website",
        locale: "sr_RS",
        siteName: "Español con Vagabundos",
    },
};

export default function RootLayout({
                                       children,
                                   }: Readonly<{
    children: React.ReactNode;
}>) {
    return (
        <html lang="sr">
        <body className={`${poppins.variable} ${chaddlewood.variable} flex min-h-screen flex-col antialiased`}>
        <Header />
        {children}
        <Footer />
        </body>
        </html>
    );
}