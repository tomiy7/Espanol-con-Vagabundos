/** Cuva fajl iz memorije (PDF trazi token u zaglavlju, pa obican link ne radi). */
export function saveFile(blob: Blob, fileName: string) {
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = fileName;
    link.click();
    // Pretrazivac mora da stigne da preuzme fajl pre brisanja iz memorije.
    setTimeout(() => URL.revokeObjectURL(url), 60_000);
}
