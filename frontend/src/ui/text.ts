/** Cümleyi noktayla bitirir; adı "A.Ş." ile biten firmadan sonra ikinci nokta konmaz. */
export const endSentence = (text: string) => (text.endsWith(".") ? text : `${text}.`);
