
import { getApiBaseUrl } from "../src/lib/api/config";
import Link from "next/link";
import { safeHtml } from "../src/lib/safeHtml";
import PreviewBanner from "../src/components/PreviewBanner";
import { getPreviewSecret } from "../src/lib/preview";

type ListItem = {
    content: string;
    items: ListItem[];
};

type Block = {
    type: string;
    data: {
        text?: string;
        level?: number;
        items?: string[] | ListItem[];
        style?: string;
        caption?: string;
        file?: { fileId: string };
    };
};

type Homepage = {
    hero_title: string;
    hero_subtitle: string;
    hero_image: string;
    content: {
        blocks?: Block[];
    } | null;
};

// Kad Directus ne odgovori, pocetna i dalje radi (bez sadrzaja iz CMS-a).
const FALLBACK_HOMEPAGE: Homepage = {
    hero_title: "Español con Vagabundos",
    hero_subtitle: "Online kursevi španskog jezika za početnike, uživo preko Zoom-a.",
    hero_image: "",
    content: null,
};

// version: skica iz Directusa (samo u pregledu), cita se serverskim tokenom.
async function getHomepage(version?: string): Promise<Homepage> {
    const token = process.env.DIRECTUS_SERVER_TOKEN;
    const draft = version && version !== "main" && token ? version : undefined;

    try {
        const res = await fetch(
            `${getApiBaseUrl("directus")}/items/homepage${draft ? `?version=${encodeURIComponent(draft)}` : ""}`,
            {
                cache: "no-store",
                signal: AbortSignal.timeout(5_000),
                headers: draft ? { Authorization: `Bearer ${token}` } : {},
            }
        );

        if (!res.ok) return FALLBACK_HOMEPAGE;

        const json = await res.json();
        return json.data ?? FALLBACK_HOMEPAGE;
    } catch {
        return FALLBACK_HOMEPAGE;
    }
}

function renderNestedList(items: ListItem[]) {
    return (
        <ul className="mt-4 space-y-2">
            {items.map((item, i) => (
                <li
                    key={i}
                    className="flex gap-3 text-[17px] leading-7 text-zinc-700"
                >
                    <span className="mt-2.5 h-2 w-2 shrink-0 rounded-full bg-purple-400" />

                    <div>
                        {item.content}

                        {item.items &&
                            item.items.length > 0 &&
                            renderNestedList(item.items)}
                    </div>
                </li>
            ))}
        </ul>
    );
}

function renderContent(content: Homepage["content"]) {
    if (!content || !content.blocks) return null;

    const blocks = content.blocks;
    const renderedBlocks = [];

    let personIndex = 0;

    for (let i = 0; i < blocks.length; i++) {
        const block = blocks[i];
        const nextBlock = blocks[i + 1];

        const isParagraphThenImage =
            block.type === "paragraph" &&
            nextBlock?.type === "image" &&
            nextBlock.data.file;

        const isImageThenParagraph =
            block.type === "image" &&
            block.data.file &&
            nextBlock?.type === "paragraph";

        if (isParagraphThenImage || isImageThenParagraph) {
            const isEven = personIndex % 2 === 0;

            const imageBlock =
                block.type === "image" ? block : nextBlock;

            const textBlock =
                block.type === "paragraph" ? block : nextBlock;

            const image = (
                <div className="flex w-full justify-center md:w-[220px]">
                    <img
                        src={`${process.env.NEXT_PUBLIC_DIRECTUS_URL}/assets/${imageBlock.data.file?.fileId}`}
                        alt={imageBlock.data.caption || ""}
                        loading="lazy"
                        className="h-36 w-36 shrink-0 rounded-full object-cover shadow-md ring-4 ring-white md:h-44 md:w-44"
                    />
                </div>
            );

            const text = (
                <div className="flex-1">
                    <p
                        className="text-[16px] leading-8 text-zinc-700"
                        dangerouslySetInnerHTML={{
                            __html: safeHtml(textBlock.data.text),
                        }}
                    />
                </div>
            );

            renderedBlocks.push(
                <div
                    key={`person-${i}`}
                    className={`my-8 flex flex-col items-center gap-6 rounded-3xl bg-mist-strong p-6 md:items-center md:gap-10 md:p-10 ${isEven ? "md:flex-row" : "md:flex-row-reverse"}`}
                >
                    {image}
                    {text}
                </div>
            );

            personIndex++;
            i++;
            continue;
        }

        if (block.type === "paragraph") {
            renderedBlocks.push(
                <p
                    key={i}
                    className="mb-5 text-[17px] leading-8 text-zinc-700"
                    dangerouslySetInnerHTML={{
                        __html: safeHtml(block.data.text),
                    }}
                />
            );

            continue;
        }

        if (block.type === "header") {
            renderedBlocks.push(
                <h2 key={i} className="mb-4 mt-14 text-2xl font-semibold leading-snug text-zinc-900 first:mt-0 md:text-[28px]">
                    <span className="box-decoration-clone rounded-md bg-sun px-2 py-0.5">
                        {block.data.text}
                    </span>
                </h2>
            );

            continue;
        }

        if (
            block.type === "list" &&
            Array.isArray(block.data.items)
        ) {
            renderedBlocks.push(
                <ul key={i} className="mb-6 space-y-2">
                    {(block.data.items as string[]).map((item, j) => (
                        <li
                            key={j}
                            className="flex gap-3 text-[17px] leading-7 text-zinc-700"
                        >
                            <span className="mt-2.5 h-2 w-2 shrink-0 rounded-full bg-purple-400" />

                            <span>{item}</span>
                        </li>
                    ))}
                </ul>
            );

            continue;
        }

        if (
            block.type === "nestedlist" &&
            Array.isArray(block.data.items)
        ) {
            renderedBlocks.push(
                <div key={i} className="mb-6">
                    {renderNestedList(
                        block.data.items as ListItem[]
                    )}
                </div>
            );

            continue;
        }

        if (
            block.type === "image" &&
            block.data.file
        ) {
            renderedBlocks.push(
                <figure
                    key={i}
                    className="my-10 flex flex-col items-center"
                >
                    <img
                        src={`${process.env.NEXT_PUBLIC_DIRECTUS_URL}/assets/${block.data.file.fileId}`}
                        alt={block.data.caption || ""}
                        loading="lazy"
                        className="max-h-[450px] rounded-3xl object-cover shadow-md"
                    />

                    {block.data.caption && (
                        <figcaption className="mt-3 text-center text-sm text-zinc-500">
                            {block.data.caption}
                        </figcaption>
                    )}
                </figure>
            );
        }
    }

    return renderedBlocks;
}

export default async function Home({
                                       searchParams,
                                   }: {
    searchParams: Promise<{ preview?: string; version?: string }>;
}) {
    const { preview, version } = await searchParams;
    const isPreview = Boolean(getPreviewSecret(preview));
    const homepage = await getHomepage(isPreview ? version : undefined);

    return (
        <div className="flex flex-1 flex-col bg-white">
            {isPreview && <PreviewBanner />}

            {/* HERO */}

            <section className="w-full bg-sky">
                <div className="mx-auto grid max-w-6xl items-center gap-10 px-6 py-14 md:grid-cols-[1.1fr_1fr] md:gap-14 md:py-20">

                    <div className="text-center md:text-left">
                        <h1 className="mb-5 font-brand text-[56px] font-normal leading-[0.95] tracking-wide text-ink sm:text-[72px] lg:text-[88px]">
                            {homepage.hero_title}
                        </h1>

                        <p className="mx-auto mb-8 max-w-xl text-lg leading-8 text-zinc-800 md:mx-0">
                            {homepage.hero_subtitle}
                        </p>

                        <div className="flex flex-wrap items-center justify-center gap-x-6 gap-y-3 md:justify-start">
                            <Link
                                href="/courses"
                                className="inline-flex items-center rounded-full bg-zinc-900 px-6 py-3 font-medium text-white transition hover:bg-zinc-700"
                            >
                                Istraži kurseve
                            </Link>

                            <Link
                                href="/enrollment"
                                className="font-medium text-zinc-900 underline decoration-zinc-900/30 decoration-2 underline-offset-[6px] transition hover:decoration-zinc-900"
                            >
                                Prijavi se na kurs
                            </Link>
                        </div>
                    </div>

                    {homepage.hero_image && (
                        <div className="flex justify-center">
                            <img
                                src={`${process.env.NEXT_PUBLIC_DIRECTUS_URL}/assets/${homepage.hero_image}`}
                                alt=""
                                width={500}
                                height={500}
                                fetchPriority="high"
                                className="aspect-square w-full max-w-[280px] rounded-full object-cover shadow-xl shadow-sky-900/15 sm:max-w-[360px] md:max-w-[460px]"
                            />
                        </div>
                    )}
                </div>
            </section>

            {/* O NAMA / CONTENT IZ DIRECTUS-A */}

            <section
                id="o-nama"
                className="mx-auto w-full max-w-6xl scroll-mt-20 px-6 py-14 md:py-20"
            >
                <div className="mx-auto max-w-3xl">
                    {renderContent(homepage.content)}
                </div>
            </section>

        </div>
    );
}
