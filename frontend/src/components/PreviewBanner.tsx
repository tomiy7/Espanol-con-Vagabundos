// Vidi se samo u pregledu iz Directusa, da profesor zna da gleda neobjavljeno.
export default function PreviewBanner() {
    return (
        <p role="status" className="bg-sun px-4 py-2 text-center text-sm font-medium text-zinc-900">
            Pregled: ovako će izgledati na sajtu. Posetioci ne vide ništa dok ne objaviš.
        </p>
    );
}
