
import Link from "next/link";
import CourseLessonsList from "./CourseLessonsList";
import BuyEbook from "../../../src/features/payments/BuyEbook";
import { notFound } from "next/navigation";
import {
    formatRsd,
    getCourse,
    parseRichText,
    type CourseLessonItem,
    type CoursePrices,
} from "../../../src/lib/api/courses";
import { ArrowLeftIcon } from "../../../src/components/icons";
import PreviewBanner from "../../../src/components/PreviewBanner";
import { getPreviewSecret } from "../../../src/lib/preview";
import { safeHtml } from "../../../src/lib/safeHtml";

type ListItem = {
    content: string;
    items: ListItem[];
};

type Block = {
    type: string;
    data: {
        text?: string;
        items?: string[] | ListItem[];
        caption?: string;
        file?: { fileId: string };
    };
};

type RichText = {
    blocks?: Block[];
} | null;

export type Lesson = CourseLessonItem;

function renderNestedList(items: ListItem[]) {
    return (
        <ul className="mb-4 ml-5 list-disc">
            {items.map((item, i) => (
                <li key={i}>
                    {item.content}
                    {item.items && item.items.length > 0 &&
                        renderNestedList(item.items)}
                </li>
            ))}
        </ul>
    );
}

function renderContent(content: RichText) {
    if (!content || !content.blocks) return null;

    return content.blocks.map((block, i) => {
        if (block.type === "paragraph") {
            return (
                <p
                    key={i}
                    className="mb-4"
                    dangerouslySetInnerHTML={{
                        __html: safeHtml(block.data.text),
                    }}
                />
            );
        }

        if (block.type === "header") {
            return (
                <h3
                    key={i}
                    className="mb-2 mt-4 text-lg font-medium"
                >
                    {block.data.text}
                </h3>
            );
        }

        if (
            block.type === "list" &&
            Array.isArray(block.data.items)
        ) {
            return (
                <ul key={i} className="mb-4 ml-5 list-disc">
                    {(block.data.items as string[]).map((item, j) => (
                        <li key={j}>{item}</li>
                    ))}
                </ul>
            );
        }

        if (
            block.type === "nestedlist" &&
            Array.isArray(block.data.items)
        ) {
            return (
                <div key={i} className="mb-4">
                    {renderNestedList(block.data.items as ListItem[])}
                </div>
            );
        }

        if (block.type === "image" && block.data.file) {
            return (
                <img
                    key={i}
                    src={`${process.env.NEXT_PUBLIC_DIRECTUS_URL}/assets/${block.data.file.fileId}`}
                    alt=""
                    className="mb-4 max-w-full rounded-md"
                />
            );
        }

        return null;
    });
}

const PRICE_ROWS: { key: "group" | "pair" | "individual"; label: string }[] = [
    { key: "group", label: "U grupi" },
    { key: "pair", label: "U paru" },
    { key: "individual", label: "Individualno" },
];

function CoursePriceList({ prices }: { prices: CoursePrices }) {
    const rows = PRICE_ROWS.flatMap((row) => {
        const amount = prices[row.key];
        return amount === null ? [] : [{ ...row, amount }];
    });

    if (rows.length === 0) {
        return (
            <p className="mb-6 text-lg font-semibold text-zinc-700">
                Cena uskoro
            </p>
        );
    }

    return (
        <dl className="mb-6 flex flex-col gap-2">
            {rows.map((row) => (
                <div key={row.key} className="flex items-baseline justify-between gap-3">
                    <dt className="text-zinc-600">{row.label}</dt>
                    <dd className="text-xl font-bold text-zinc-900">
                        {formatRsd(row.amount)}
                    </dd>
                </div>
            ))}
        </dl>
    );
}

export default async function CoursePage({
                                             params,
                                             searchParams,
                                         }: {
    params: Promise<{ id: string }>;
    searchParams: Promise<{ preview?: string }>;
}) {
    const { id } = await params;
    const previewSecret = getPreviewSecret((await searchParams).preview);

    const course = await getCourse(id, previewSecret);

    if (!course) {
        notFound();
    }

    const lessons = course.lessons;

    return (
        <>
        {previewSecret && <PreviewBanner />}
        <main className="flex-1 bg-mist px-4 py-10 sm:px-6 sm:py-16">
            <div className="mx-auto grid w-full max-w-5xl gap-8 lg:grid-cols-[1fr_320px]">

                <section className="min-w-0">
                    <Link
                        href="/courses"
                        className="mb-6 inline-flex items-center gap-2 text-sm font-medium text-zinc-600 transition hover:text-zinc-900"
                    >
                        <ArrowLeftIcon /> Svi kursevi
                    </Link>

                    <div className="mb-8 rounded-3xl border border-zinc-200 bg-white p-6 sm:p-8">
                        <h1 className="mb-5 text-3xl font-bold leading-tight text-zinc-900 sm:text-4xl">
                            {course.name}
                        </h1>

                        <div className="leading-7 text-zinc-600">
                            {renderContent(parseRichText(course.description) as RichText)}
                        </div>
                    </div>

                    {lessons.length > 0 ? (
                        <CourseLessonsList
                            lessons={lessons}
                            courseId={id}
                            linkQuery={previewSecret ? `?preview=${encodeURIComponent(previewSecret)}` : ""}
                        />
                    ) : (
                        <section>
                            <h2 className="mb-4 text-2xl font-semibold text-zinc-900">
                                Šta te očekuje na kursu?
                            </h2>

                            <p className="rounded-2xl border border-dashed border-zinc-300 bg-white p-6 text-zinc-500">
                                Lekcije će uskoro biti dostupne.
                            </p>
                        </section>
                    )}
                </section>

                <aside className="lg:sticky lg:top-6 lg:self-start">
                    <div className="rounded-3xl border border-zinc-200 bg-white p-6 shadow-sm">
                        <p className="mb-3 text-sm text-zinc-500">
                            Cena kursa po osobi
                        </p>

                        <CoursePriceList prices={course.prices} />

                        <Link
                            href={`/enrollment?courseId=${course.id}`}
                            className="block w-full rounded-full bg-lavender px-6 py-3.5 text-center font-semibold text-zinc-900 transition hover:bg-lavender-strong"
                        >
                            Prijavi se na kurs
                        </Link>

                        <p className="mt-3 text-center text-xs leading-5 text-zinc-500">
                            Biraš individualno, u paru ili u grupi. Uplatnicu dobijaš kad grupa dobije datum prvog časa.
                        </p>

                        {course.prices.ebook !== null && (
                            <div className="mt-6 border-t border-zinc-200 pt-6">
                                <p className="mb-2 font-semibold text-zinc-900">
                                    E-book uz kurs
                                </p>

                                <p className="text-sm leading-6 text-zinc-600">
                                    Dodatni materijal za učenje i vežbanje, uključen u
                                    cenu kursa. Samo e-book:{" "}
                                    <span className="font-semibold text-zinc-900">
                                        {formatRsd(course.prices.ebook)}
                                    </span>
                                </p>
                                <BuyEbook courseId={course.id} />
                            </div>
                        )}
                    </div>
                </aside>
            </div>
        </main>
        </>
    );
}
